using System.Diagnostics;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Albums.Responses;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public union CreateAlbumResult(AlbumApplicationResponse, NotFound, Failure, ValidationFailed, Conflict);

    public record CreateAlbumCommand(
        long UserId,
        string Title,
        string? Description,
        int? ReleaseYear,
        Guid PictureIntentId)
        : ICommand<CreateAlbumResult>;

    public class CreateAlbumCommandHandler(
        IEventBus eventBus,
        IDatabase database,
        UploadIntentValidator uploadIntentValidator,
        ILogger<CreateAlbumCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        AlbumConfiguration albumConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration)
        : ICommandHandler<CreateAlbumCommand, CreateAlbumResult>
    {
        public async ValueTask<CreateAlbumResult> Handle(CreateAlbumCommand request, CancellationToken cancellationToken)
        {
            var ownerName = await database.Users
                .AsNoTracking()
                .Where(user => user.Id == request.UserId)
                .Select(user => user.Name)
                .SingleOrDefaultAsync(cancellationToken);
            if (ownerName == null)
            {
                logger.LogWarning("User {UserId} not found", request.UserId);
                return new NotFound($"User {request.UserId} not found");
            }

            var pictureIntent = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration, request.PictureIntentId, request.UserId, UploadIntentPurpose.AlbumPicture, cancellationToken);
            if (pictureIntent is not UploadIntent intent)
                return pictureIntent switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    Conflict error => error,
                    _ => throw new UnreachableException("The success case is handled above."),
                };
            intent.Consume();
            var title = request.Title.Trim();
            var finalPictureKey = albumConfiguration.Routes.BuildOriginalPicturePath(request.UserId, intent.ObjectName);

            var album = new Album
            {
                OwnerUserId = request.UserId,
                Title = title,
                NormalizedTitle = title.ToUpperInvariant(),
                Description = request.Description,
                ReleaseYear = request.ReleaseYear,
                Pictures = new AlbumPictures
                {
                    OriginalName = intent.ObjectName,
                    OriginalKey = finalPictureKey,
                    SmallName = intent.ObjectName,
                    MediumName = intent.ObjectName,
                    LargeName = intent.ObjectName
                }
            };

            await database.Albums.AddAsync(album, cancellationToken);

            var publishResult = await PublishCreateAlbumEventAsync(album.Id, intent, finalPictureKey, cancellationToken);
            if (publishResult != null)
                return publishResult;

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                database.Albums.Entry(album).State = EntityState.Detached;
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
                logger.LogError(exception, "Failed to save album for user {UserId}", request.UserId);
                return new Failure($"Failed to create album for user {request.UserId}");
            }

            logger.LogInformation("Created album {AlbumId} for user {UserId}", album.Id, request.UserId);

            return AlbumApplicationResponse.FromEntity(album, ownerName, trackCount: 0, coverTrackIds: []);
        }

        async Task<Failure?> PublishCreateAlbumEventAsync(
            Guid albumId,
            UploadIntent pictureIntent,
            string finalPictureKey,
            CancellationToken cancellationToken)
        {
            try
            {
                await eventBus.PublishAsync(
                    new CreateAlbumResourcesEvent(
                        albumId,
                        pictureIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        finalPictureKey,
                        new ImageSize(
                            albumConfiguration.Routes.SmallPicturesPath,
                            albumConfiguration.PicturesSizes.SmallPictureWidth,
                            albumConfiguration.PicturesSizes.SmallPictureHeight),
                        new ImageSize(
                            albumConfiguration.Routes.MediumPicturesPath,
                            albumConfiguration.PicturesSizes.MediumPictureWidth,
                            albumConfiguration.PicturesSizes.MediumPictureHeight),
                        new ImageSize(
                            albumConfiguration.Routes.LargePicturesPath,
                            albumConfiguration.PicturesSizes.LargePictureWidth,
                            albumConfiguration.PicturesSizes.LargePictureHeight)),
                    cancellationToken);
                return null;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish create album event for album {AlbumId}", albumId);
                return new Failure($"Failed to publish create album event for album {albumId}");
            }
        }
    }
}
