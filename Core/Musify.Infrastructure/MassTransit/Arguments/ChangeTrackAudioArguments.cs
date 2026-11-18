namespace Musify.Infrastructure.MassTransit.Arguments
{
    public record ChangeTrackAudioArguments(
        Guid TrackId,
        string AudioFolderKey,
        string DurationSecondsVariable);
}
