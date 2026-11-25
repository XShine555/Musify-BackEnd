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
        int TrackCount,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt)
    {
        public static AdminPlayListApplicationResponse FromEntity(PlayList playList, string ownerName, int trackCount) =>
            new AdminPlayListApplicationResponse(
                playList.Id,
                playList.Name,
                playList.Description,
                playList.UserId,
                ownerName,
                playList.Visibility,
                trackCount,
                playList.LifeCycleStatus,
                playList.CreatedAt,
                playList.UpdatedAt);
    }
}
