using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Domain.Entities.Albums;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums.Services
{
    public static class AlbumDeletionService
    {
        /// <summary>
        /// Removes the album and requests the deletion of its pictures. Both happen when the caller saves the changes.
        /// </summary>
        public static async Task DeleteAsync(
            IDatabase database,
            IEventBus eventBus,
            Album album,
            CancellationToken cancellationToken)
        {
            database.Albums.Remove(album);

            var pictures = album.Pictures;
            if (pictures == null)
                return;

            await eventBus.PublishAsync(
                new DeletePicturesEvent(
                    UploadIntentPurpose.AlbumPicture,
                    album.OwnerUserId,
                    pictures.OriginalKey,
                    pictures.OriginalName,
                    pictures.SmallName,
                    pictures.MediumName,
                    pictures.LargeName),
                cancellationToken);
        }
    }
}
