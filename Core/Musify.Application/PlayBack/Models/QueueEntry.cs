using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Models
{
    public record QueueEntry(
        Guid Id,
        Guid TrackId,
        Guid? SourceItemId,
        long OriginalOrder,
        PlayBackEntryOrigin Origin,
        bool IsPriority = false);
}
