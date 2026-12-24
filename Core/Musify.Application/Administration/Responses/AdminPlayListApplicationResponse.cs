using Musify.Application.Shared;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration.Responses
{
    public record AdminPlayListApplicationResponse(
        Guid Id,
        string Name,
        string? Description,
        long OwnerUserId,
        string OwnerName,
        PlaylistVisibility Visibility,
        bool IsFeatured,
        int TrackCount,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        IReadOnlyList<CoAuthorApplicationResponse> CoAuthors)
    {
        public static AdminPlayListApplicationResponse FromEntity(PlayList playList, string ownerName, int trackCount) =>
            new AdminPlayListApplicationResponse(
                playList.Id,
                playList.Name,
                playList.Description,
                playList.UserId,
                ownerName,
                playList.Visibility,
                playList.FeaturedAt.HasValue,
                trackCount,
                playList.LifeCycleStatus,
                playList.CreatedAt,
                playList.UpdatedAt,
                playList.CoAuthors
                    .Where(coAuthor => coAuthor.Status == CoAuthorStatus.Accepted)
                    .OrderBy(coAuthor => coAuthor.AcceptedAt)
                    .ThenBy(coAuthor => coAuthor.UserId)
                    .Select(coAuthor => new CoAuthorApplicationResponse(coAuthor.UserId, coAuthor.User.Name))
                    .ToList());
    }
}
