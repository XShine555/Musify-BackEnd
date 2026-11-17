using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Persistence;

namespace Musify.Infrastructure.Jobs
{
    public class PlayBackDeviceCleanupJob(
        Database database,
        WorkerConfiguration configuration,
        ILogger<PlayBackDeviceCleanupJob> logger)
    {
        public async Task RunAsync(CancellationToken cancellationToken)
        {
            var cutoff = DateTime.UtcNow.AddDays(-configuration.PlayBackDeviceRetentionDays);
            var deleted = await database.PlayBackDevices
                .Where(device => device.LastSeenAt < cutoff)
                .ExecuteDeleteAsync(cancellationToken);

            logger.LogInformation("Deleted {Count} stale playback devices", deleted);
        }
    }
}
