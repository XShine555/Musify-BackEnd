using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists.Responses
{
    public record PlayListApplicationResponse(
        Guid Id,
        string Name,
        string? Description,
        string? SmallImageKeyName,
        string? MediumImageKeyName,
        string? LargeImageKeyName,
        long OwnerUserId,
        string OwnerName,
        PlaylistVisibility Visibility,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        int TrackCount,
        IReadOnlyList<Guid> CoverTrackIds,
        IReadOnlyList<CoAuthorApplicationResponse> CoAuthors,
        ResourceRole Role)
    {
        public const int CoverTrackCount = 4;

        public static PlayListApplicationResponse FromEntity(
            PlayList playList,
            string ownerName,
            int trackCount,
            IReadOnlyList<Guid> coverTrackIds,
            long? requestingUserId)
        {
            return new PlayListApplicationResponse(
                playList.Id,
                playList.Name,
                playList.Description,
                playList.Pictures?.SmallName,
                playList.Pictures?.MediumName,
                playList.Pictures?.LargeName,
                playList.UserId,
                ownerName,
                playList.Visibility,
                playList.CreatedAt,
                playList.UpdatedAt,
                trackCount,
                coverTrackIds,
                playList.CoAuthors
                    .Where(coAuthor => coAuthor.Status == CoAuthorStatus.Accepted)
                    .OrderBy(coAuthor => coAuthor.AcceptedAt)
                    .ThenBy(coAuthor => coAuthor.UserId)
                    .Select(coAuthor => new CoAuthorApplicationResponse(coAuthor.UserId, coAuthor.User.Name))
                    .ToList(),
                PlayListAccess.GetRole(playList, requestingUserId));
        }
    }
}
