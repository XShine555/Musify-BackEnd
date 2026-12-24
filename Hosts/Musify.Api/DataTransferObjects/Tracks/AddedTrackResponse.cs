using Musify.Api.DataTransferObjects.CoAuthors;
using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Tracks
{
    /// <summary>A <see cref="TrackResponse"/> with the date it was added to the list that returns it.</summary>
    public sealed record AddedTrackResponse(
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
        IReadOnlyList<TrackAlbumResponse> Albums,
        DateTime AddedAt);
}
