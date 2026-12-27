using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Users.Responses;

namespace Musify.Application.Users
{
    public union GetListeningStatsResult(ListeningStatsResponse, Forbidden);

    public record GetListeningStatsQuery(long ViewerId, long UserId) : IQuery<GetListeningStatsResult>;

    public class GetListeningStatsQueryHandler(IDatabase database, TimeProvider timeProvider)
        : IQueryHandler<GetListeningStatsQuery, GetListeningStatsResult>
    {
        public const int StreakBlockDays = 60;

        public async ValueTask<GetListeningStatsResult> Handle(GetListeningStatsQuery request, CancellationToken cancellationToken)
        {
            if (request.ViewerId != request.UserId)
                return new Forbidden($"Listening stats of user {request.UserId} are not visible to viewer {request.ViewerId}");

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var weekAgo = now.AddDays(-7);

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

            var streakDays = await CountStreakDaysAsync(request.UserId, now.Date, cancellationToken);

            return new ListeningStatsResponse(tracksThisWeek, (int)Math.Round(secondsThisWeek), streakDays);
        }

        // Reads backwards in blocks, so the cost depends on the streak and not on the whole history of the user.
        async Task<int> CountStreakDaysAsync(long userId, DateTime today, CancellationToken cancellationToken)
        {
            var streakDays = 0;

            while (true)
            {
                var blockEnd = today.AddDays(1 - streakDays);
                var blockStart = blockEnd.AddDays(-StreakBlockDays);
                var listenedDates = await database.ListeningHistories
                    .AsNoTracking()
                    .Where(l => l.UserId == userId && l.IsCounted && l.ListenedAt >= blockStart && l.ListenedAt < blockEnd)
                    .Select(l => l.ListenedAt.Date)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                var listenedDateSet = listenedDates.ToHashSet();
                var blockStreakDays = Enumerable.Range(1, StreakBlockDays)
                    .TakeWhile(daysBefore => listenedDateSet.Contains(blockEnd.AddDays(-daysBefore)))
                    .Count();
                streakDays += blockStreakDays;

                if (blockStreakDays < StreakBlockDays)
                    return streakDays;
            }
        }
    }
}
