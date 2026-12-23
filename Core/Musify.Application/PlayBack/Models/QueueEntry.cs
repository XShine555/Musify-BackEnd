using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Models
{
    public record QueueEntry(
        Guid Id,
        Guid TrackId,
        Guid? SourceItemId,
        long OriginalOrder,
        PlayBackEntryOrigin Origin)
    {
        public PlayBackQueueSection Section { get; init; } = PlayBackQueueSection.Context;

        public bool IsPlayed { get; init; }
    }
}
