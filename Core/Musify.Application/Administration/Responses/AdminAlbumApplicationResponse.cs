using Musify.Domain.Entities.Albums;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration.Responses
{
    public record AdminAlbumApplicationResponse(
        Guid Id,
        string Title,
        string? Description,
        int? ReleaseYear,
        long OwnerUserId,
        string OwnerName,
        int TrackCount,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt)
    {
        public static AdminAlbumApplicationResponse FromEntity(Album album, string ownerName, int trackCount) =>
            new AdminAlbumApplicationResponse(
                album.Id,
                album.Title,
                album.Description,
                album.ReleaseYear,
                album.OwnerUserId,
                ownerName,
                trackCount,
                album.LifeCycleStatus,
                album.CreatedAt,
                album.UpdatedAt);
    }
}
