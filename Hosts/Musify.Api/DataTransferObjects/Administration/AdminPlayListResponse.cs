using Musify.Api.DataTransferObjects.CoAuthors;
using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminPlayListResponse(
        Guid Id,
        string Name,
        string? Description,
        string OwnerUserId,
        string OwnerName,
        PlaylistVisibility Visibility,
        bool IsFeatured,
        int TrackCount,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        IReadOnlyList<CoAuthorResponse> CoAuthors);
}
