using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Domain.Entities.Administration;

namespace Musify.Infrastructure.Jobs
{
    public class StorageUsageJob(
        IServiceScopeFactory scopeFactory,
        ILogger<StorageUsageJob> logger,
        ApplicationStorageConfiguration storageConfiguration,
        StorageUsageConfiguration usageConfiguration,
        TrackConfiguration trackConfiguration,
        PlayListConfiguration playListConfiguration,
        AlbumConfiguration albumConfiguration,
        TimeProvider timeProvider)
        : BackgroundService
    {
        static readonly HashSet<string> _imageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".webp",
            ".jpg",
            ".jpeg",
            ".png",
            ".gif",
            ".avif"
        };

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            logger.LogInformation(
                "StorageUsageJob started (interval: {Interval}s)",
                usageConfiguration.MeasurementIntervalSeconds);

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(usageConfiguration.MeasurementIntervalSeconds));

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
                    logger.LogError(exception, "Error in StorageUsageJob");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        internal async Task RunAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<IDatabase>();
            var storageService = scope.ServiceProvider.GetRequiredService<IStorageService>();

            var audioBytes = 0L;
            var imageBytes = 0L;
            var metadataBytes = 0L;
            var audioFiles = 0L;
            var imageFiles = 0L;
            var metadataFiles = 0L;

            foreach (var prefix in GetContentPrefixes())
            {
                await foreach (var item in storageService.ListObjectsAsync(
                    storageConfiguration.Bucket,
                    prefix,
                    cancellationToken))
                {
                    if (IsAudio(item.Key))
                    {
                        audioBytes += item.SizeBytes;
                        audioFiles++;
                    }
                    else if (IsImage(item.Key))
                    {
                        imageBytes += item.SizeBytes;
                        imageFiles++;
                    }
                    else
                    {
                        metadataBytes += item.SizeBytes;
                        metadataFiles++;
                    }
                }
            }

            var now = timeProvider.GetUtcNow().UtcDateTime;
            database.StorageUsageSnapshots.Add(new StorageUsageSnapshot
            {
                MeasuredAt = now,
                AudioBytes = audioBytes,
                ImageBytes = imageBytes,
                MetadataBytes = metadataBytes,
                AudioFileCount = audioFiles,
                ImageFileCount = imageFiles,
                MetadataFileCount = metadataFiles
            });
            await database.SaveChangesAsync(cancellationToken);

            var retentionCutoff = now.AddDays(-usageConfiguration.SnapshotRetentionDays);
            var deletedCount = await database.StorageUsageSnapshots
                .Where(snapshot => snapshot.MeasuredAt < retentionCutoff)
                .ExecuteDeleteAsync(cancellationToken);

            logger.LogInformation(
                "Measured storage usage: {AudioBytes} audio bytes, {ImageBytes} image bytes, {MetadataBytes} other bytes; "
                + "deleted {DeletedCount} old snapshots",
                audioBytes,
                imageBytes,
                metadataBytes,
                deletedCount);
        }

        IReadOnlyList<string> GetContentPrefixes() =>
            new[]
            {
                trackConfiguration.Routes.UploadsFolder,
                trackConfiguration.Routes.ParentFolder,
                playListConfiguration.Routes.UploadsFolder,
                playListConfiguration.Routes.ParentFolders,
                albumConfiguration.Routes.UploadsFolder,
                albumConfiguration.Routes.ParentFolders
            }
            .Distinct(StringComparer.Ordinal)
            .ToList();

        bool IsAudio(string key)
        {
            var segments = key.Split('/');

            return segments.Contains(trackConfiguration.Routes.OriginalAudiosFolder)
                || segments.Contains(trackConfiguration.Routes.ProcessedAudioFolder);
        }

        static bool IsImage(string key) => _imageExtensions.Contains(Path.GetExtension(key));
    }
}
