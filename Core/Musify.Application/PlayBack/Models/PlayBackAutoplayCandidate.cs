using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayBack.Models
{
    public sealed record PlayBackAutoplayCandidate(
        Guid TrackId,
        long OwnerUserId,
        IReadOnlyList<long> CoAuthorUserIds,
        IReadOnlyList<Genre> Genres,
        bool IsLiked,
        DateTime? LastListenedAt);
}
