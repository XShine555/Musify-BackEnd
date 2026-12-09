using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union GetLastTrackListenedByUserIdResult(TrackApplicationResponse, NotFound);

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
                .Include(t => t.Track.AlbumTracks)
                .ThenInclude(entry => entry.Album)
                .Include(t => t.Track.CoAuthors.Where(c => c.Status == CoAuthorStatus.Accepted))
                .ThenInclude(c => c.User)
                .Where(t => t.UserId == query.UserId)
                .OrderByDescending(t => t.ListenedAt)
                .Select(t => TrackApplicationResponse.FromEntity(t.Track, t.Track.ListeningHistories.Count(l => l.IsCounted), query.UserId))
                .FirstOrDefaultAsync(cancellationToken);

            if (track == null)
                return new NotFound("No track found for the given user ID.");

            return track;
        }
    }
}
