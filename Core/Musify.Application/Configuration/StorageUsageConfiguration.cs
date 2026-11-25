using System.ComponentModel.DataAnnotations;

namespace Musify.Application.Configuration
{
    public class StorageUsageConfiguration
    {
        public const string SectionName = "StorageUsage";

        [Range(1, long.MaxValue)]
        public long CapacityBytes { get; set; } = 1024L * 1024 * 1024 * 1024;

        [Range(60, 604800)]
        public int MeasurementIntervalSeconds { get; set; } = 3600;

        [Range(1, 365)]
        public int SnapshotRetentionDays { get; set; } = 30;
    }
}
