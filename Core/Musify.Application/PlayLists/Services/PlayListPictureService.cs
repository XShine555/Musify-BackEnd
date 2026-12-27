using Musify.Application.Configuration;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists.Services
{
    public class PlayListPictureService(
        PictureChangeService pictureChangeService,
        ApplicationStorageConfiguration storageConfiguration,
        PlayListConfiguration playListConfiguration)
    {
        public Task<PictureChangeResult> ChangeAsync(
            PlayList playList,
            long userId,
            Guid imageIntentId,
            CancellationToken cancellationToken) =>
            pictureChangeService.ChangeAsync(
                userId,
                imageIntentId,
                UploadIntentPurpose.PlayListPicture,
                $"playlist {playList.Id}",
                pictureIntent =>
                {
                    var images = playListConfiguration.Routes.BuildImageSizes(playListConfiguration.PicturesSizes);

                    return new ChangePlayListPictureSourceEvent(
                        playList.Id,
                        pictureIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        playListConfiguration.Routes.BuildOriginalPicturePath(playList.UserId, pictureIntent.ObjectName),
                        images.Small,
                        images.Medium,
                        images.Large);
                },
                cancellationToken);
    }
}
