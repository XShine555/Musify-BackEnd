using Musify.Application.Configuration;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Domain.Entities.Albums;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums.Services
{
    public class AlbumPictureService(
        UploadProcessingStarter uploadProcessingStarter,
        ApplicationStorageConfiguration storageConfiguration,
        AlbumConfiguration albumConfiguration)
    {
        /// <summary>The album keeps its current picture until the worker has processed the new one.</summary>
        public Task<UploadProcessingStartResult> ChangeAsync(
            Album album,
            long userId,
            Guid imageIntentId,
            CancellationToken cancellationToken) =>
            uploadProcessingStarter.StartAsync(
                userId,
                [new ExpectedUpload(imageIntentId, UploadIntentPurpose.AlbumPicture)],
                $"change picture of album {album.Id}",
                intents =>
                {
                    var pictureIntent = intents[0];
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
