namespace Musify.Api.DataTransferObjects.Administration
{
    public record StorageUsageResponse(
        long CapacityBytes,
        long UsedBytes,
        long AudioBytes,
        long ImageBytes,
        long MetadataBytes,
        DateTime MeasuredAt,
        long? AudioFileCount,
        long? ImageFileCount,
        long? MetadataFileCount);
}
