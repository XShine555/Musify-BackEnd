using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Persistence;

namespace Musify.Infrastructure.Jobs
{
    public class PlayBackReceiptCleanupJob(
        Database database,
        WorkerConfiguration configuration,
        ILogger<PlayBackReceiptCleanupJob> logger,
        TimeProvider timeProvider)
        : IDailyJob
    {
        public async Task RunAsync(CancellationToken cancellationToken)
        {
            var cutoff = timeProvider.GetUtcNow().UtcDateTime.AddDays(-configuration.PlayBackReceiptRetentionDays);
            var deleted = await database.PlayBackCommandReceipts
                .Where(receipt => receipt.CreatedAt < cutoff)
                .ExecuteDeleteAsync(cancellationToken);

            logger.LogInformation("Deleted {Count} expired playback command receipts", deleted);
        }
    }
}
