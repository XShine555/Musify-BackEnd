using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;

namespace Musify.Application.Tracks
{
    public union GetLastTrackListenedByUserIdResult(TrackApplicationResponse, NotFound) : IAppResult<TrackApplicationResponse>;

    public record GetLastTrackListenedByUserIdQuery(long UserId) : IQuery<GetLastTrackListenedByUserIdResult>;

    public class GetLastTrackListenedByUserIdQueryHandler(IDatabase database)
        : IQueryHandler<GetLastTrackListenedByUserIdQuery, GetLastTrackListenedByUserIdResult>
    {
        public async ValueTask<GetLastTrackListenedByUserIdResult> Handle(GetLastTrackListenedByUserIdQuery query, CancellationToken cancellationToken)
        {
            var track = await database.ListeningHistories
                .AsNoTracking()
                .Include(t => t.Track.Owner)
                .Include(t => t.Track.Tags)
                .Where(t => t.UserId == query.UserId)
                .OrderByDescending(t => t.ListenedAt)
                .Select(t => TrackApplicationResponse.FromEntity(t.Track, t.Track.ListeningHistories.Count(l => l.IsCounted)))
                .FirstOrDefaultAsync(cancellationToken);

            if (track == null)
                return new NotFound("No track found for the given user ID.");

            return track;
        }
    }
}
