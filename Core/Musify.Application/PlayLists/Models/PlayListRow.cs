using Musify.Application.PlayLists.Responses;
using Musify.Domain.Entities.PlayLists;

namespace Musify.Application.PlayLists.Models
{
    /// <summary>A playlist with the data of its owner and tracks that every playlist response shows.</summary>
    public sealed record PlayListRow(
        PlayList PlayList,
        string OwnerName,
        int TrackCount,
        IReadOnlyList<Guid> CoverTrackIds)
    {
        public PlayListApplicationResponse ToResponse(long? requestingUserId) =>
            PlayListApplicationResponse.FromEntity(PlayList, OwnerName, TrackCount, CoverTrackIds, requestingUserId);
    }
}
