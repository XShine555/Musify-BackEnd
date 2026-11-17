using Musify.Domain.ValueObjects;

namespace Musify.Infrastructure.MassTransit.Logs
{
    public record ChangeTrackAudioLog(
        Guid TrackId,
        string? PreviousAudioFolderName,
        double PreviousDurationSeconds,
        ProcessingStatus PreviousTranscodeStatus = ProcessingStatus.Failed);
}
