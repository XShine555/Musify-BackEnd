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
                    playList.Pictures = new PlayListPictures
                    {
                        OriginalName = pictureIntent.ObjectName,
                        SmallName = pictureIntent.ObjectName,
                        MediumName = pictureIntent.ObjectName,
                        LargeName = pictureIntent.ObjectName
                    };

                    return new ChangePlayListPictureSourceEvent(
                        playList.Id,
                        pictureIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        playListConfiguration.Routes.BuildOriginalPicturePath(playList.UserId, pictureIntent.ObjectName),
                        new ImageSize(
                            playListConfiguration.Routes.SmallPicturesPath,
                            playListConfiguration.PicturesSizes.SmallPictureWidth,
                            playListConfiguration.PicturesSizes.SmallPictureHeight),
                        new ImageSize(
                            playListConfiguration.Routes.MediumPicturesPath,
                            playListConfiguration.PicturesSizes.MediumPictureWidth,
                            playListConfiguration.PicturesSizes.MediumPictureHeight),
                        new ImageSize(
                            playListConfiguration.Routes.LargePicturesPath,
                            playListConfiguration.PicturesSizes.LargePictureWidth,
                            playListConfiguration.PicturesSizes.LargePictureHeight));
                },
                cancellationToken);
    }
}
