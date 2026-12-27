using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;

namespace Musify.Infrastructure.Jobs
{
    public class TemporaryUploadsCleanupJob(
        IServiceScopeFactory scopeFactory,
        ILogger<TemporaryUploadsCleanupJob> logger,
        ApplicationStorageConfiguration storageConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration,
        TimeProvider timeProvider)
        : PeriodicJob(
            nameof(TemporaryUploadsCleanupJob),
            TimeSpan.FromSeconds(uploadIntentConfiguration.TemporalCleanUpJobIntervalSeconds),
            logger,
            timeProvider)
    {
        internal override async Task RunAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var storageService = scope.ServiceProvider.GetRequiredService<IStorageService>();

            var cutOff = TimeProvider.GetUtcNow().UtcDateTime.AddDays(-uploadIntentConfiguration.TemporalUploadsRetentionDays);
            var deleted = 0;
            var errors = 0;

            await foreach (var (key, lastModified, _) in storageService.ListObjectsAsync(
                storageConfiguration.Bucket,
                uploadIntentConfiguration.TemporalRootPrefix,
                cancellationToken))
            {
                if (lastModified >= cutOff)
                    continue;

                try
                {
                    await storageService.RemoveFileAsync(storageConfiguration.Bucket, key, cancellationToken);
                    deleted++;
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    errors++;
                    Logger.LogWarning(exception, "Failed to delete orphaned temp object {Key}", key);
                }
            }

            if (deleted > 0 || errors > 0)
            {
                Logger.LogInformation("TemporaryUploadsCleanupJob: deleted {Deleted} orphaned objects, {Errors} errors", deleted, errors);
            }
        }
    }
}
