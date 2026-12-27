using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Infrastructure.Persistence;

namespace Musify.Infrastructure.Jobs
{
    /// <summary>
    /// Runs a job every day at a fixed UTC time, once among all the workers. A run that was missed while no worker was
    /// up is done at the next start, and a failed one is tried again.
    /// </summary>
    public sealed class DailyJobRunner<TJob>(
        string name,
        TimeOnly runAt,
        IServiceScopeFactory scopeFactory,
        ILogger<TJob> logger,
        TimeProvider timeProvider)
        : PeriodicJob(name, _checkInterval, logger, timeProvider)
        where TJob : IDailyJob
    {
        static readonly TimeSpan _checkInterval = TimeSpan.FromMinutes(1);

        static readonly TimeSpan _retryDelay = TimeSpan.FromMinutes(15);

        DateTime _nextAttemptAt = DateTime.MinValue;

        internal override async Task RunAsync(CancellationToken cancellationToken)
        {
            var now = TimeProvider.GetUtcNow().UtcDateTime;
            if (now < _nextAttemptAt)
                return;

            var scheduledToday = now.Date + runAt.ToTimeSpan();
            var scheduledAt = scheduledToday <= now ? scheduledToday : scheduledToday.AddDays(-1);

            // Kept when the job fails or another worker is running it.
            _nextAttemptAt = now + _retryDelay;

            if (await TryCompleteAsync(scheduledAt, cancellationToken))
                _nextAttemptAt = scheduledAt.AddDays(1);
        }

        /// <summary>Returns false while another worker is running the job.</summary>
        async Task<bool> TryCompleteAsync(DateTime scheduledAt, CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();

            await database.Database.ExecuteSqlAsync(
                $"""INSERT INTO "DailyJobRuns" ("Name") VALUES ({Name}) ON CONFLICT DO NOTHING""",
                cancellationToken);

            // The row stays locked during the run: another worker skips it, and a crash frees it without recording the run.
            await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
            var lastRun = await database.DailyJobRuns
                .FromSql($"""SELECT * FROM "DailyJobRuns" WHERE "Name" = {Name} FOR UPDATE SKIP LOCKED""")
                .SingleOrDefaultAsync(cancellationToken);

            if (lastRun == null)
                return false;

            if (lastRun.LastScheduledAt.HasValue && lastRun.LastScheduledAt.Value >= scheduledAt)
                return true;

            await RunJobAsync(cancellationToken);

            lastRun.LastScheduledAt = scheduledAt;
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return true;
        }

        async Task RunJobAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<TJob>().RunAsync(cancellationToken);
        }
    }
}
