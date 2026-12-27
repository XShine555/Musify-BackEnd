using Musify.Application.Configuration;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists.Services
{
    public class PlayListPictureService(
        UploadProcessingStarter uploadProcessingStarter,
        ApplicationStorageConfiguration storageConfiguration,
        PlayListConfiguration playListConfiguration)
    {
        /// <summary>The playlist keeps its current picture until the worker has processed the new one.</summary>
        public Task<UploadProcessingStartResult> ChangeAsync(
            PlayList playList,
            long userId,
            Guid imageIntentId,
            CancellationToken cancellationToken) =>
            uploadProcessingStarter.StartAsync(
                userId,
                [new ExpectedUpload(imageIntentId, UploadIntentPurpose.PlayListPicture)],
                $"change picture of playlist {playList.Id}",
                intents =>
                {
                    var pictureIntent = intents[0];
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
