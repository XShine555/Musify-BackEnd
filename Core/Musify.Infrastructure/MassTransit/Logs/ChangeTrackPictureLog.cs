using Musify.Domain.ValueObjects;

namespace Musify.Infrastructure.MassTransit.Logs
{
    public record ChangeTrackPictureLog(
        Guid TrackId,
        string? PreviousOriginalPictureKey,
        string? PreviousSmallPictureKey,
        string? PreviousMediumPictureKey,
        string? PreviousLargePictureKey,
        ProcessingStatus PreviousProcessingStatus = ProcessingStatus.Failed);
}
