using System.Diagnostics;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayLists.Responses;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union CreatePlayListResult(PlayListApplicationResponse, NotFound, ValidationFailed, Conflict, Failure);

    public record CreatePlayListCommand(
        long UserId,
        string Name,
        string? Description,
        Guid? PictureIntentId,
        PlaylistVisibility Visibility = PlaylistVisibility.Private)
        : ICommand<CreatePlayListResult>;

    public class CreatePlayListCommandHandler(
        IEventBus eventBus,
        IDatabase database,
        UploadIntentValidator uploadIntentValidator,
        ILogger<CreatePlayListCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        PlayListConfiguration playListConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration)
        : ICommandHandler<CreatePlayListCommand, CreatePlayListResult>
    {
        sealed record ResolvedPlayListPictures(PlayListPictures? Pictures, UploadIntent? Intent);

        public async ValueTask<CreatePlayListResult> Handle(CreatePlayListCommand request, CancellationToken cancellationToken)
        {
            var ownerName = await database.Users
                .AsNoTracking()
                .Where(u => u.Id == request.UserId)
                .Select(u => u.Name)
                .SingleOrDefaultAsync(cancellationToken);
            if (ownerName == null)
            {
                logger.LogWarning("User {UserId} not found", request.UserId);
                return new NotFound($"User {request.UserId} not found");
            }

            var picturesResult = await ResolvePicturesAsync(request, cancellationToken);
            if (picturesResult is not ResolvedPlayListPictures resolvedPictures)
                return picturesResult switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    Conflict error => error,
                    _ => throw new UnreachableException("The success case is handled above."),
                };

            var playList = new PlayList
            {
                UserId = request.UserId,
                Name = request.Name,
                NormalizedName = request.Name.Trim().ToUpperInvariant(),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Pictures = resolvedPictures.Pictures,
                Visibility = request.Visibility
            };
            await database.PlayLists.AddAsync(playList, cancellationToken);

            if (resolvedPictures.Intent != null)
            {
                var finalPictureKey = BuildFinalPictureKey(resolvedPictures.Intent);
                var publishResult = await PublishCreatePlayListEventAsync(playList.Id, resolvedPictures.Intent, finalPictureKey, cancellationToken);
                if (publishResult != null)
                    return publishResult;
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                database.PlayLists.Entry(playList).State = EntityState.Detached;
                logger.LogWarning(exception, "Upload intent changed concurrently");
                var concurrencyError = await UploadIntentValidator.CreateConcurrencyErrorAsync(exception, cancellationToken);
                return concurrencyError switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    Conflict error => error,
                };
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to save playlist for user {UserId}", request.UserId);
                return new Failure($"Failed to create playlist for user {request.UserId}");
            }

            logger.LogInformation("Created playlist {PlayListId} for user {UserId}", playList.Id, request.UserId);
            return PlayListApplicationResponse.FromEntity(
                playList,
                ownerName,
                trackCount: 0,
                coverTrackIds: [],
                requestingUserId: request.UserId);
        }

        union ResolvePlayListPicturesResult(ResolvedPlayListPictures, NotFound, ValidationFailed, Conflict);

        async ValueTask<ResolvePlayListPicturesResult> ResolvePicturesAsync(
            CreatePlayListCommand request, CancellationToken cancellationToken)
        {
            if (!request.PictureIntentId.HasValue)
                return new ResolvedPlayListPictures(null, null);

            var validation = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration, request.PictureIntentId.Value, request.UserId, UploadIntentPurpose.PlayListPicture, cancellationToken);

            if (validation is not UploadIntent pictureIntent)
                return validation switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    Conflict error => error,
                    _ => throw new UnreachableException("The success case is handled above."),
                };

            pictureIntent.Consume();

            return new ResolvedPlayListPictures(new PlayListPictures
            {
                OriginalName = pictureIntent.ObjectName,
                OriginalKey = BuildFinalPictureKey(pictureIntent),
                SmallName = pictureIntent.ObjectName,
                MediumName = pictureIntent.ObjectName,
                LargeName = pictureIntent.ObjectName
            }, pictureIntent);
        }

        string BuildFinalPictureKey(UploadIntent pictureIntent) =>
            playListConfiguration.Routes.BuildOriginalPicturePath(pictureIntent.UserId, pictureIntent.ObjectName);

        async Task<Failure?> PublishCreatePlayListEventAsync(
            Guid playListId,
            UploadIntent pictureIntent,
            string finalPictureKey,
            CancellationToken cancellationToken)
        {
            try
            {
                await eventBus.PublishAsync(
                    new CreatePlayListResourcesEvent(
                        playListId,
                        pictureIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        finalPictureKey,
                        new ImageSize(
                            playListConfiguration.Routes.SmallPicturesPath,
                            playListConfiguration.PicturesSizes.SmallPictureWidth,
                            playListConfiguration.PicturesSizes.SmallPictureHeight),
                        new ImageSize(
                            playListConfiguration.Routes.MediumPicturesPath,
                            playListConfiguration.PicturesSizes.MediumPictureWidth,
                            playListConfiguration.PicturesSizes.MediumPictureHeight),
                        new ImageSize(
                            playListConfiguration.Routes.LargePicturesPath,
                            playListConfiguration.PicturesSizes.LargePictureWidth,
                            playListConfiguration.PicturesSizes.LargePictureHeight)),
                    cancellationToken);
                return null;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish create playlist event for playlist {PlayListId}", playListId);
                return new Failure($"Failed to publish create playlist event for playlist {playListId}");
            }
        }
    }
}
