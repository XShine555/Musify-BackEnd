using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models
{
    public record QueueEntry(
        Guid Id,
        Guid TrackId,
        Guid? SourceItemId,
        long OriginalOrder,
        PlayBackContextType Origin,
        bool IsPriority = false);
}
