using System.Diagnostics;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union ChangePlayListImageResult(PlayListApplicationResponse, NotFound, Forbidden, Failure, ValidationFailed, Conflict);

    public record ChangePlayListImageCommand(
        long UserId,
        Guid PlayListId,
        Guid ImageIntentId)
        : ICommand<ChangePlayListImageResult>;

    public class ChangePlayListImageCommandHandler(
        IEventBus eventBus,
        IDatabase database,
        PlayListAccess playListAccess,
        UploadIntentValidator uploadIntentValidator,
        ILogger<ChangePlayListImageCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        PlayListConfiguration playListConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration)
        : ICommandHandler<ChangePlayListImageCommand, ChangePlayListImageResult>
    {
        public async ValueTask<ChangePlayListImageResult> Handle(ChangePlayListImageCommand request, CancellationToken cancellationToken)
        {
            var playListEntity = await database.PlayLists.SingleOrDefaultAsync(pl => pl.Id == request.PlayListId, cancellationToken);
            if (playListEntity == null)
            {
                logger.LogInformation("Playlist {PlayListId} not found", request.PlayListId);
                return new NotFound($"Playlist {request.PlayListId} not found");
            }

            if (!await playListAccess.CanEditAsync(playListEntity, request.UserId, cancellationToken))
            {
                logger.LogWarning("User {UserId} is not an owner or co-author of playlist {PlayListId}", request.UserId, request.PlayListId);
                return new Forbidden($"User {request.UserId} is not an owner or co-author of playlist {request.PlayListId}");
            }

            var validation = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration,
                request.ImageIntentId,
                request.UserId,
                UploadIntentPurpose.PlayListPicture,
                cancellationToken);
            if (validation is not UploadIntent pictureIntent)
                return validation switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    Conflict error => error,
                    _ => throw new UnreachableException("The success case is handled above."),
                };
            pictureIntent.Consume();
            playListEntity.Pictures = new PlayListPictures
            {
                OriginalName = pictureIntent.ObjectName,
                SmallName = pictureIntent.ObjectName,
                MediumName = pictureIntent.ObjectName,
                LargeName = pictureIntent.ObjectName
            };
            var finalPictureKey = playListConfiguration.Routes.BuildOriginalPicturePath(
                playListEntity.UserId,
                pictureIntent.ObjectName);

            var publishResult = await PublishChangePlayListPictureSourceEventAsync(
                playListEntity.Id, pictureIntent, finalPictureKey, cancellationToken);
            if (publishResult != null)
                return publishResult;

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception)
            {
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
                logger.LogError(exception, "Failed to change picture of playlist {PlayListId}", playListEntity.Id);
                return new Failure($"Failed to change picture of playlist {playListEntity.Id}");
            }

            logger.LogInformation("Changed picture of playlist {PlayListId}", playListEntity.Id);
            return await PlayListResponseLoader.LoadAsync(database, playListEntity, request.UserId, cancellationToken);
        }

        async Task<Failure?> PublishChangePlayListPictureSourceEventAsync(
            Guid playListId,
            UploadIntent pictureIntent,
            string finalPictureKey,
            CancellationToken cancellationToken)
        {
            try
            {
                await eventBus.PublishAsync(
                    new ChangePlayListPictureSourceEvent(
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
                logger.LogError(exception, "Failed to publish change playlist picture source event for playlist {PlayListId}", playListId);
                return new Failure($"Failed to publish change playlist picture source event for playlist {playListId}");
            }
        }
    }
}
