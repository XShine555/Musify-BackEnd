using Musify.Api.DataTransferObjects.CoAuthors;
using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Tracks
{
    public sealed record TrackResponse(
        Guid Id,
        string Title,
        string? Artist,
        ProcessingStatus AudioStatus,
        double Duration,
        int ListensCount,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        string OwnerUserId,
        IReadOnlyCollection<Genre> Tags,
        bool IsExplicit,
        IReadOnlyList<CoAuthorResponse> CoAuthors,
        ResourceRole Role,
        IReadOnlyList<TrackAlbumResponse> Albums);
}
