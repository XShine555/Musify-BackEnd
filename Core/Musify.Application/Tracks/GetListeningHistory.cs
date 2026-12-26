using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union GetListeningHistoryResult(IReadOnlyList<TrackApplicationResponse>, Forbidden);

    public record GetListeningHistoryQuery(long ViewerId, long UserId) : IQuery<GetListeningHistoryResult>;

    public class GetListeningHistoryQueryHandler(
        IDatabase database)
        : IQueryHandler<GetListeningHistoryQuery, GetListeningHistoryResult>
    {
        public const int ListSize = 15;

        public async ValueTask<GetListeningHistoryResult> Handle(GetListeningHistoryQuery query, CancellationToken cancellationToken)
        {
            if (query.ViewerId != query.UserId)
                return new Forbidden($"Listening history of user {query.UserId} is not visible to viewer {query.ViewerId}");

            var recentTrackIds = await database.ListeningHistories
                .AsNoTracking()
                .Where(l => l.UserId == query.UserId && l.IsCounted)
                .Where(l => l.Track.LifeCycleStatus == LifeCycleStatus.Active)
                .GroupBy(l => l.TrackId)
                .OrderByDescending(g => g.Max(l => l.ListenedAt))
                .Select(g => g.Key)
                .Take(ListSize)
                .ToListAsync(cancellationToken);

            var tracksById = await database.Tracks
                .AsNoTracking()
                .Include(t => t.Owner)
                .Include(t => t.Tags)
                .IncludeAlbums()
                .Include(t => t.CoAuthors.Where(c => c.Status == CoAuthorStatus.Accepted))
                .ThenInclude(c => c.User)
                .Where(t => recentTrackIds.Contains(t.Id))
                .Select(t => new { t.Id, Track = t, ListensCount = t.ListeningHistories.Count(l => l.IsCounted) })
                .ToDictionaryAsync(t => t.Id, cancellationToken);

            return recentTrackIds
                .Select(id => tracksById[id])
                .Select(t => TrackApplicationResponse.FromEntity(t.Track, t.ListensCount, query.UserId))
                .ToList();
        }
    }
}
