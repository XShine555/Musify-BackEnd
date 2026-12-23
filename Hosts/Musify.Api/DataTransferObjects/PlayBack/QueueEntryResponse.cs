using System.Text.Json.Serialization;
using Musify.Api.Serialization;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.DataTransferObjects.PlayBack
{
    public sealed record QueueEntryResponse(
        Guid Id,
        Guid TrackId,
        Guid? SourceItemId,
        long OriginalOrder,
        [property: JsonConverter(typeof(StrictStringEnumConverter<PlayBackEntryOrigin>))] PlayBackEntryOrigin Origin,
        bool IsPriority,
        [property: JsonConverter(typeof(StrictStringEnumConverter<PlayBackQueueSection>))] PlayBackQueueSection Section);
}
