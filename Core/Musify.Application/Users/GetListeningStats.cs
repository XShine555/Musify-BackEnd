using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Users
{
    public union GetListeningStatsResult(ListeningStatsResponse, Forbidden);

    public record GetListeningStatsQuery(long ViewerId, long UserId) : IQuery<GetListeningStatsResult>;

    public class GetListeningStatsQueryHandler(IDatabase database, TimeProvider timeProvider)
        : IQueryHandler<GetListeningStatsQuery, GetListeningStatsResult>
    {
        public async ValueTask<GetListeningStatsResult> Handle(GetListeningStatsQuery request, CancellationToken cancellationToken)
        {
            if (request.ViewerId != request.UserId)
                return new Forbidden($"Listening stats of user {request.UserId} are not visible to viewer {request.ViewerId}");

            var weekAgo = timeProvider.GetUtcNow().UtcDateTime.AddDays(-7);

            var thisWeekHistory = database.ListeningHistories
                .AsNoTracking()
                .Where(l => l.UserId == request.UserId && l.ListenedAt >= weekAgo);

            var tracksThisWeek = await thisWeekHistory
                .Where(l => l.IsCounted)
                .Select(l => l.TrackId)
                .Distinct()
                .CountAsync(cancellationToken);

            var secondsThisWeek = await thisWeekHistory
                .Join(database.Tracks.AsNoTracking(), l => l.TrackId, t => t.Id, (l, t) => l.PlayedSeconds ?? (l.IsCounted ? t.DurationSeconds : 0))
                .SumAsync(cancellationToken);

            var listenedDates = await database.ListeningHistories
                .AsNoTracking()
                .Where(l => l.UserId == request.UserId && l.IsCounted)
                .Select(l => l.ListenedAt.Date)
                .Distinct()
                .ToListAsync(cancellationToken);

            var listenedDateSet = listenedDates.ToHashSet();
            var streakDays = 0;
            var day = timeProvider.GetUtcNow().UtcDateTime.Date;
            while (listenedDateSet.Contains(day))
            {
                streakDays++;
                day = day.AddDays(-1);
            }

            return new ListeningStatsResponse(tracksThisWeek, (int)Math.Round(secondsThisWeek), streakDays);
        }
    }
}
