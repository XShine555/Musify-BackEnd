using Musify.Application.Shared;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks.Responses
{
    public record TrackApplicationResponse(
        Guid Id,
        string Title,
        string? Artist,
        ProcessingStatus AudioStatus,
        double Duration,
        int ListensCount,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        long OwnerUserId,
        IReadOnlyCollection<Genre> Tags,
        bool IsExplicit,
        IReadOnlyList<CoAuthorApplicationResponse> CoAuthors,
        ResourceRole Role,
        IReadOnlyList<TrackAlbumApplicationResponse> Albums)
    {
        public static TrackApplicationResponse FromEntity(Track track, int listensCount, long? requestingUserId) =>
            new TrackApplicationResponse(
                track.Id,
                track.Title,
                track.Owner.Name,
                track.Audio.TranscodeStatus,
                track.DurationSeconds,
                listensCount,
                track.CreatedAt,
                track.UpdatedAt,
                track.OwnerUserId,
                track.Tags.Select(tag => tag.Tag).ToList(),
                track.IsExplicit,
                track.CoAuthors
                    .Where(coAuthor => coAuthor.Status == CoAuthorStatus.Accepted)
                    .OrderBy(coAuthor => coAuthor.AcceptedAt)
                    .ThenBy(coAuthor => coAuthor.UserId)
                    .Select(coAuthor => new CoAuthorApplicationResponse(coAuthor.UserId, coAuthor.User.Name))
                    .ToList(),
                TrackAccess.GetRole(track, requestingUserId),
                track.AlbumTracks
                    .Where(albumTrack => albumTrack.Album.LifeCycleStatus == LifeCycleStatus.Active)
                    .OrderBy(albumTrack => albumTrack.AddedAt)
                    .ThenBy(albumTrack => albumTrack.AlbumId)
                    .Select(albumTrack => new TrackAlbumApplicationResponse(albumTrack.AlbumId, albumTrack.Album.Title))
                    .ToList());
    }
}
