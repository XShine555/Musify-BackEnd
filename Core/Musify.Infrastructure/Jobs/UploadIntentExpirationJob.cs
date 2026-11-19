using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Domain.ValueObjects;

namespace Musify.Infrastructure.Jobs
{
    public class UploadIntentExpirationJob(
        IServiceScopeFactory scopeFactory,
        ILogger<UploadIntentExpirationJob> logger,
        UploadIntentConfiguration uploadIntentConfiguration,
        TimeProvider timeProvider)
        : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            logger.LogInformation("UploadIntentExpirationJob started (interval: {Interval}s)", uploadIntentConfiguration.ExpirationJobIntervalSeconds);

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(uploadIntentConfiguration.ExpirationJobIntervalSeconds));

            do
            {
                try
                {
                    await RunAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Error in UploadIntentExpirationJob");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        internal async Task RunAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<IDatabase>();
            var now = timeProvider.GetUtcNow().UtcDateTime;

            var expiredCount = await database.UploadIntents
                .Where(intent => intent.Status == UploadIntentStatus.Issued && intent.ExpiresAt < now)
                .ExecuteUpdateAsync(
                    updates => updates
                        .SetProperty(intent => intent.Status, UploadIntentStatus.Expired)
                        .SetProperty(intent => intent.Version, intent => intent.Version + 1),
                    cancellationToken);

            if (expiredCount > 0)
                logger.LogInformation("Marked {Count} upload intents as Expired", expiredCount);

            if (uploadIntentConfiguration.ExpiredIntentsRetentionDays < 0)
                return;

            var retentionCutoff = now.AddDays(-uploadIntentConfiguration.ExpiredIntentsRetentionDays);
            var deletedCount = await database.UploadIntents
                .Where(intent => intent.Status == UploadIntentStatus.Expired && intent.ExpiresAt < retentionCutoff)
                .ExecuteDeleteAsync(cancellationToken);

            if (deletedCount > 0)
            {
                logger.LogInformation("Deleted {Count} old Expired upload intents past retention window", deletedCount);
            }
        }
    }
}
