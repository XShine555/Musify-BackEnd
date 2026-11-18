namespace Musify.Application.Events
{
    public record ChangeTrackAudioEvent(
        Guid TrackId,
        string SourceBucket,
        string SourceKey,
        string DestinationBucket,
        string DestinationFolderKey);
}
