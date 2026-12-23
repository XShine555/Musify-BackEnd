using System.Text.Json.Serialization;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.Serialization;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.DataTransferObjects.PlayBack
{
    public sealed record PlayBackStateResponse(
        IReadOnlyList<QueueEntryResponse> Items,
        Guid? CurrentEntryId,
        PlayBackContextDto? Context,
        bool Shuffle,
        [property: JsonConverter(typeof(StrictStringEnumConverter<PlayBackRepeatMode>))] PlayBackRepeatMode Repeat,
        bool IsAutoplayEnabled,
        Guid? ActiveDeviceId,
        DateTime? UpdatedAt,
        double PositionSeconds,
        long PositionRevision,
        bool IsPlaying);
}
