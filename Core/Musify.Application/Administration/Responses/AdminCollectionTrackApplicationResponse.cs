using Musify.Domain.Entities.Tracks;

namespace Musify.Application.Administration.Responses
{
    public record AdminCollectionTrackApplicationResponse(
        Guid Id,
        string Title,
        long OwnerUserId,
        string OwnerName,
        double Duration)
    {
        public static AdminCollectionTrackApplicationResponse FromEntity(Track track) =>
            new AdminCollectionTrackApplicationResponse(
                track.Id,
                track.Title,
                track.OwnerUserId,
                track.Owner.Name,
                track.DurationSeconds);
    }
}
