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
                    var images = albumConfiguration.Routes.BuildImageSizes(albumConfiguration.PicturesSizes);

                    return new ChangeAlbumPictureSourceEvent(
                        album.Id,
                        pictureIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        albumConfiguration.Routes.BuildOriginalPicturePath(album.OwnerUserId, pictureIntent.ObjectName),
                        images.Small,
                        images.Medium,
                        images.Large);
                },
                cancellationToken);
    }
}
