using Musify.Domain.Entities.Administration;

namespace Musify.Application.Administration.Responses
{
    public record StorageUsageApplicationResponse(
        long CapacityBytes,
        long UsedBytes,
        long AudioBytes,
        long ImageBytes,
        long MetadataBytes,
        DateTime MeasuredAt,
        long? AudioFileCount = null,
        long? ImageFileCount = null,
        long? MetadataFileCount = null)
    {
        public static StorageUsageApplicationResponse FromEntity(StorageUsageSnapshot snapshot, long capacityBytes) =>
            new StorageUsageApplicationResponse(
                capacityBytes,
                snapshot.AudioBytes + snapshot.ImageBytes + snapshot.MetadataBytes,
                snapshot.AudioBytes,
                snapshot.ImageBytes,
                snapshot.MetadataBytes,
                snapshot.MeasuredAt,
                snapshot.AudioFileCount,
                snapshot.ImageFileCount,
                snapshot.MetadataFileCount);
    }
}
