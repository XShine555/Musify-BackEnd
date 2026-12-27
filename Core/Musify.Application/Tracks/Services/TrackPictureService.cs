using Musify.Application.Configuration;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks.Services
{
    public class TrackPictureService(
        PictureChangeService pictureChangeService,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration)
    {
        public Task<PictureChangeResult> ChangeAsync(
            Track track,
            long userId,
            Guid imageIntentId,
            CancellationToken cancellationToken) =>
            pictureChangeService.ChangeAsync(
                userId,
                imageIntentId,
                UploadIntentPurpose.TrackPicture,
                $"track {track.Id}",
                pictureIntent =>
                {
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
