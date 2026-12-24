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
                    return new ChangeTrackPictureSourceEvent(
                        track.Id,
                        pictureIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        trackConfiguration.Routes.BuildOriginalPicturePath(track.OwnerUserId, pictureIntent.ObjectName),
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
                            trackConfiguration.PicturesSizes.LargePictureHeight));
                },
                cancellationToken);
    }
}
