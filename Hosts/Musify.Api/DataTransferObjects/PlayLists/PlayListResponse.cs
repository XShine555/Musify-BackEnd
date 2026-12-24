using Musify.Api.DataTransferObjects.CoAuthors;
using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.PlayLists
{
    public sealed record PlayListResponse(
        Guid Id,
        string Name,
        string? Description,
        string? SmallImageKeyName,
        string? MediumImageKeyName,
        string? LargeImageKeyName,
        string OwnerUserId,
        string OwnerName,
        PlaylistVisibility Visibility,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        int TrackCount,
        IReadOnlyList<Guid> CoverTrackIds,
        IReadOnlyList<CoAuthorResponse> CoAuthors,
        ResourceRole Role);
}
