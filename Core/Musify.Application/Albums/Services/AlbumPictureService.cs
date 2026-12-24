using Musify.Application.Configuration;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Domain.Entities.Albums;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums.Services
{
    public class AlbumPictureService(
        PictureChangeService pictureChangeService,
        ApplicationStorageConfiguration storageConfiguration,
        AlbumConfiguration albumConfiguration)
    {
        public Task<PictureChangeResult> ChangeAsync(
            Album album,
            long userId,
            Guid imageIntentId,
            CancellationToken cancellationToken) =>
            pictureChangeService.ChangeAsync(
                userId,
                imageIntentId,
                UploadIntentPurpose.AlbumPicture,
                $"album {album.Id}",
                pictureIntent =>
                {
                    album.Pictures = new AlbumPictures
                    {
                        OriginalName = pictureIntent.ObjectName,
                        SmallName = pictureIntent.ObjectName,
                        MediumName = pictureIntent.ObjectName,
                        LargeName = pictureIntent.ObjectName
                    };

                    return new ChangeAlbumPictureSourceEvent(
                        album.Id,
                        pictureIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        albumConfiguration.Routes.BuildOriginalPicturePath(album.OwnerUserId, pictureIntent.ObjectName),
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
                            albumConfiguration.PicturesSizes.LargePictureHeight));
                },
                cancellationToken);
    }
}
