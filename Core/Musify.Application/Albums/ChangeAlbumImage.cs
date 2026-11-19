using System.Diagnostics;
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
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public union ChangeAlbumImageResult(AlbumApplicationResponse, NotFound, Forbidden, Failure, ValidationFailed, Conflict) : IAppResult<AlbumApplicationResponse>;

    public record ChangeAlbumImageCommand(
        long UserId,
        Guid AlbumId,
        Guid ImageIntentId)
        : ICommand<ChangeAlbumImageResult>;

    public class ChangeAlbumImageCommandHandler(
        IEventBus eventBus,
        IDatabase database,
        UploadIntentValidator uploadIntentValidator,
        ILogger<ChangeAlbumImageCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        AlbumConfiguration albumConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration)
        : ICommandHandler<ChangeAlbumImageCommand, ChangeAlbumImageResult>
    {
        public async ValueTask<ChangeAlbumImageResult> Handle(ChangeAlbumImageCommand request, CancellationToken cancellationToken)
        {
            var album = await database.Albums
                .SingleOrDefaultAsync(a => a.Id == request.AlbumId, cancellationToken);
            if (album == null)
            {
                logger.LogInformation("Album {AlbumId} not found", request.AlbumId);
                return new NotFound($"Album {request.AlbumId} not found");
            }

            if (album.OwnerUserId != request.UserId)
            {
                logger.LogWarning("Album {AlbumId} does not belong to user {UserId}", request.AlbumId, request.UserId);
                return new Forbidden($"Album {request.AlbumId} does not belong to user {request.UserId}");
            }

            var validation = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration,
                request.ImageIntentId,
                request.UserId,
                UploadIntentPurpose.AlbumPicture,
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
                logger.LogError(exception, "Failed to change picture of album {AlbumId}", request.AlbumId);
                return new Failure($"Failed to change picture of album {request.AlbumId}");
            }

            logger.LogInformation("Changed picture of album {AlbumId}", album.Id);
            return await AlbumResponseLoader.LoadAsync(database, album, cancellationToken);
        }

        async Task<Failure?> PublishChangeAlbumPictureSourceEventAsync(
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
                return null;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish change album picture source event for album {AlbumId}", albumId);
                return new Failure($"Failed to publish change album picture source event for album {albumId}");
            }
        }
    }
}
