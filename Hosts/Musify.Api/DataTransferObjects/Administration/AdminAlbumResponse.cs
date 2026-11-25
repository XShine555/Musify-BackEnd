using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminAlbumResponse(
        Guid Id,
        string Title,
        string? Description,
        int? ReleaseYear,
        string OwnerUserId,
        string OwnerName,
        int TrackCount,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt);
}
