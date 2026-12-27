using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
        : PeriodicJob(
            nameof(UploadIntentExpirationJob),
            TimeSpan.FromSeconds(uploadIntentConfiguration.ExpirationJobIntervalSeconds),
            logger,
            timeProvider)
    {
        internal override async Task RunAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<IDatabase>();
            var now = TimeProvider.GetUtcNow().UtcDateTime;

            var expiredCount = await database.UploadIntents
                .Where(intent => intent.Status == UploadIntentStatus.Issued && intent.ExpiresAt < now)
                .ExecuteUpdateAsync(
                    updates => updates
                        .SetProperty(intent => intent.Status, UploadIntentStatus.Expired)
                        .SetProperty(intent => intent.Version, intent => intent.Version + 1),
                    cancellationToken);

            if (expiredCount > 0)
                Logger.LogInformation("Marked {Count} upload intents as Expired", expiredCount);

            var retentionCutoff = now.AddDays(-uploadIntentConfiguration.ExpiredIntentsRetentionDays);
            var deletedCount = await database.UploadIntents
                .Where(intent => intent.Status == UploadIntentStatus.Expired && intent.ExpiresAt < retentionCutoff)
                .ExecuteDeleteAsync(cancellationToken);

            if (deletedCount > 0)
            {
                Logger.LogInformation("Deleted {Count} old Expired upload intents past retention window", deletedCount);
            }
        }
    }
}
