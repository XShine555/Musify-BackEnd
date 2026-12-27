using Musify.Application.Configuration;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks.Services
{
    public class TrackPictureService(
        UploadProcessingStarter uploadProcessingStarter,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration)
    {
        /// <summary>The track keeps its current picture until the worker has processed the new one.</summary>
        public Task<UploadProcessingStartResult> ChangeAsync(
            Track track,
            long userId,
            Guid imageIntentId,
            CancellationToken cancellationToken) =>
            uploadProcessingStarter.StartAsync(
                userId,
                [new ExpectedUpload(imageIntentId, UploadIntentPurpose.TrackPicture)],
                $"change picture of track {track.Id}",
                intents =>
                {
                    var pictureIntent = intents[0];
                    var images = trackConfiguration.Routes.BuildImageSizes(trackConfiguration.PicturesSizes);

                    return new ChangeTrackPictureSourceEvent(
                        track.Id,
                        pictureIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        trackConfiguration.Routes.BuildOriginalPicturePath(track.OwnerUserId, pictureIntent.ObjectName),
                        images.Small,
                        images.Medium,
                        images.Large);
                },
                cancellationToken);
    }
}
