using ErrorOr;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Albums.Responses;
using Musify.Application.Albums.Services;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public record ChangeAlbumImageCommand(
        long UserId,
        Guid AlbumId,
        Guid ImageIntentId)
        : ICommand<ErrorOr<AlbumApplicationResponse>>;

    public class ChangeAlbumImageCommandHandler(
        IEventBus eventBus,
        IDatabase database,
        UploadIntentValidator uploadIntentValidator,
        ILogger<ChangeAlbumImageCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        AlbumConfiguration albumConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration)
        : ICommandHandler<ChangeAlbumImageCommand, ErrorOr<AlbumApplicationResponse>>
    {
        public async ValueTask<ErrorOr<AlbumApplicationResponse>> Handle(ChangeAlbumImageCommand request, CancellationToken cancellationToken)
        {
            var album = await database.Albums
                .SingleOrDefaultAsync(a => a.Id == request.AlbumId, cancellationToken);
            if (album == null)
            {
                logger.LogInformation("Album {AlbumId} not found", request.AlbumId);
                return Error.NotFound();
            }

            if (album.OwnerUserId != request.UserId)
            {
                logger.LogWarning("Album {AlbumId} does not belong to user {UserId}", request.AlbumId, request.UserId);
                return Error.Forbidden();
            }

            var validation = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration,
                request.ImageIntentId,
                request.UserId,
                UploadIntentPurpose.AlbumPicture,
                cancellationToken);
            if (validation.IsError)
                return validation.Errors;

            var pictureIntent = validation.Value;
            pictureIntent.Consume();
            album.Pictures = new AlbumPictures
            {
                OriginalName = pictureIntent.ObjectName,
                SmallName = pictureIntent.ObjectName,
                MediumName = pictureIntent.ObjectName,
                LargeName = pictureIntent.ObjectName
            };
            var finalPictureKey = albumConfiguration.Routes.BuildOriginalPicturePath(request.UserId, pictureIntent.ObjectName);

            var publishResult = await PublishChangeAlbumPictureSourceEventAsync(
                album.Id, pictureIntent, finalPictureKey, cancellationToken);
            if (publishResult.IsError)
                return publishResult.Errors;

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                logger.LogWarning(exception, "Upload intent changed concurrently");
                return await UploadIntentValidator.CreateConcurrencyErrorAsync(exception, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change picture of album {AlbumId}", request.AlbumId);
                return Error.Failure(description: $"Failed to change picture of album {request.AlbumId}");
            }

            logger.LogInformation("Changed picture of album {AlbumId}", album.Id);
            return await AlbumResponseLoader.LoadAsync(database, album, cancellationToken);
        }

        async Task<ErrorOr<Success>> PublishChangeAlbumPictureSourceEventAsync(
            Guid albumId,
            UploadIntent pictureIntent,
            string finalPictureKey,
            CancellationToken cancellationToken)
        {
            try
            {
                await eventBus.PublishAsync(
                    new ChangeAlbumPictureSourceEvent(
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
                return new Success();
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish change album picture source event for album {AlbumId}", albumId);
                return Error.Failure(description: $"Failed to publish change album picture source event for album {albumId}");
            }
        }
    }
}
