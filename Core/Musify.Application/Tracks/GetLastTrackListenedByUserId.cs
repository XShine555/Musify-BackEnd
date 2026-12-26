using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union GetLastTrackListenedByUserIdResult(TrackApplicationResponse, NotFound, Forbidden);

    public record GetLastTrackListenedByUserIdQuery(long ViewerId, long UserId) : IQuery<GetLastTrackListenedByUserIdResult>;

    public class GetLastTrackListenedByUserIdQueryHandler(IDatabase database)
        : IQueryHandler<GetLastTrackListenedByUserIdQuery, GetLastTrackListenedByUserIdResult>
    {
        public async ValueTask<GetLastTrackListenedByUserIdResult> Handle(GetLastTrackListenedByUserIdQuery query, CancellationToken cancellationToken)
        {
            if (query.ViewerId != query.UserId)
                return new Forbidden($"Last track of user {query.UserId} is not visible to viewer {query.ViewerId}");

            var track = await database.ListeningHistories
                .AsNoTracking()
                .Include(t => t.Track.Owner)
                .Include(t => t.Track.Tags)
                .Include(t => t.Track.AlbumTracks)
                .ThenInclude(entry => entry.Album)
                .Include(t => t.Track.CoAuthors.Where(c => c.Status == CoAuthorStatus.Accepted))
                .ThenInclude(c => c.User)
                .Where(t => t.UserId == query.UserId && t.Track.LifeCycleStatus == LifeCycleStatus.Active)
                .OrderByDescending(t => t.ListenedAt)
                .Select(t => TrackApplicationResponse.FromEntity(t.Track, t.Track.ListeningHistories.Count(l => l.IsCounted), query.UserId))
                .FirstOrDefaultAsync(cancellationToken);

            if (track == null)
                return new NotFound("No track found for the given user ID.");

            return track;
        }
    }
}
