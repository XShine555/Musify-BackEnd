using Musify.Application.Shared;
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
        bool IsExplicit,
        double Duration,
        ProcessingStatus AudioStatus,
        LifeCycleStatus LifeCycleStatus,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        IReadOnlyList<CoAuthorApplicationResponse> CoAuthors)
    {
        public static AdminTrackApplicationResponse FromEntity(Track track) =>
            new AdminTrackApplicationResponse(
                track.Id,
                track.Title,
                track.OwnerUserId,
                track.Owner.Name,
                track.Tags.Select(tag => tag.Tag).ToList(),
                track.IsExplicit,
                track.DurationSeconds,
                track.Audio.TranscodeStatus,
                track.LifeCycleStatus,
                track.CreatedAt,
                track.UpdatedAt,
                track.CoAuthors
                    .Where(coAuthor => coAuthor.Status == CoAuthorStatus.Accepted)
                    .OrderBy(coAuthor => coAuthor.AcceptedAt)
                    .ThenBy(coAuthor => coAuthor.UserId)
                    .Select(coAuthor => new CoAuthorApplicationResponse(coAuthor.UserId, coAuthor.User.Name))
                    .ToList());
    }
}
