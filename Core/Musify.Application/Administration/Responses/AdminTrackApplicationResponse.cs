using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration.Responses
{
    public record AdminTrackApplicationResponse(
        Guid Id,
        string Title,
        long OwnerUserId,
        string OwnerName,
        IReadOnlyCollection<Genre> Tags,
        double Duration,
        ProcessingStatus AudioStatus,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt)
    {
        public static AdminTrackApplicationResponse FromEntity(Track track) =>
            new AdminTrackApplicationResponse(
                track.Id,
                track.Title,
                track.OwnerUserId,
                track.Owner.Name,
                track.Tags.Select(tag => tag.Tag).ToList(),
                track.DurationSeconds,
                track.Audio.TranscodeStatus,
                track.LifeCycleStatus,
                track.CreatedAt,
                track.UpdatedAt);
    }
}
