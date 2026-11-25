using System.Diagnostics;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union ChangeTrackImageResult(TrackApplicationResponse, NotFound, Forbidden, Failure, ValidationFailed, Conflict);

    public record ChangeTrackImageCommand(
        long UserId,
        Guid TrackId,
        Guid ImageIntentId)
        : ICommand<ChangeTrackImageResult>;

    public class ChangeTrackImageCommandHandler(
        IDatabase database,
        TrackAccess trackAccess,
        IEventBus eventBus,
        UploadIntentValidator uploadIntentValidator,
        ILogger<ChangeTrackImageCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration)
        : ICommandHandler<ChangeTrackImageCommand, ChangeTrackImageResult>
    {
        public async ValueTask<ChangeTrackImageResult> Handle(
            ChangeTrackImageCommand request,
            CancellationToken cancellationToken)
        {
            var track = await database.Tracks
                .Include(item => item.Owner)
                .Include(item => item.Tags)
                .SingleOrDefaultAsync(item => item.Id == request.TrackId, cancellationToken);
            if (track == null)
            {
                logger.LogInformation("Track {TrackId} not found", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }

            if (!await trackAccess.CanEditAsync(track, request.UserId, cancellationToken))
            {
                logger.LogWarning("User {UserId} unauthorized to change picture of track {TrackId}", request.UserId, request.TrackId);
                return new Forbidden($"User {request.UserId} is not an owner or co-author of track {request.TrackId}");
            }

            var validation = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration,
                request.ImageIntentId,
                request.UserId,
                UploadIntentPurpose.TrackPicture,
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

            var finalPictureKey = trackConfiguration.Routes.BuildOriginalPicturePath(
                track.OwnerUserId,
                pictureIntent.ObjectName);

            try
            {
                await eventBus.PublishAsync(
                    new ChangeTrackPictureSourceEvent(
                        track.Id,
                        pictureIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        finalPictureKey,
                        new ImageSize(
                            trackConfiguration.Routes.SmallPicturesPath,
                            trackConfiguration.PicturesSizes.SmallPictureWidth,
                            trackConfiguration.PicturesSizes.SmallPictureHeight),
                        new ImageSize(
                            trackConfiguration.Routes.MediumPicturesPath,
                            trackConfiguration.PicturesSizes.MediumPictureWidth,
                            trackConfiguration.PicturesSizes.MediumPictureHeight),
                        new ImageSize(
                            trackConfiguration.Routes.LargePicturesPath,
                            trackConfiguration.PicturesSizes.LargePictureWidth,
                            trackConfiguration.PicturesSizes.LargePictureHeight)),
                    cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish track image change for track {TrackId}", track.Id);
                return new Failure($"Failed to change picture of track {track.Id}");
            }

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
                logger.LogError(exception, "Failed to change picture of track {TrackId}", track.Id);
                return new Failure($"Failed to change picture of track {track.Id}");
            }

            return await TrackResponseLoader.LoadAsync(database, track, request.UserId, cancellationToken);
        }
    }
}
