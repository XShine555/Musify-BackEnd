using ErrorOr;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public record ChangeTrackImageCommand(
        long UserId,
        Guid TrackId,
        Guid ImageIntentId)
        : ICommand<ErrorOr<TrackApplicationResponse>>;

    public class ChangeTrackImageCommandHandler(
        IDatabase database,
        IEventBus eventBus,
        UploadIntentValidator uploadIntentValidator,
        ILogger<ChangeTrackImageCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration)
        : ICommandHandler<ChangeTrackImageCommand, ErrorOr<TrackApplicationResponse>>
    {
        public async ValueTask<ErrorOr<TrackApplicationResponse>> Handle(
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
                return Error.NotFound();
            }

            if (track.OwnerUserId != request.UserId)
            {
                logger.LogWarning("User {UserId} unauthorized to change picture of track {TrackId}", request.UserId, request.TrackId);
                return Error.Unauthorized();
            }

            var validation = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration,
                request.ImageIntentId,
                request.UserId,
                cancellationToken);
            if (validation.IsError) return validation.Errors;

            var pictureIntent = validation.Value;
            if (pictureIntent.Purpose != UploadIntentPurpose.TrackPicture)
            {
                return Error.Validation(description: "The upload intent is not for a track picture.");
            }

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
                return Error.Failure(description: $"Failed to change picture of track {track.Id}");
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change picture of track {TrackId}", track.Id);
                return Error.Failure(description: $"Failed to change picture of track {track.Id}");
            }

            return await TrackResponseLoader.LoadAsync(database, track, cancellationToken);
        }
    }
}
