using System.Text.Json.Serialization;
using Musify.Api.Serialization;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.DataTransferObjects.PlayBack.Settings
{
    public sealed record RepeatPlayBackSettingRequest(
        [property: JsonConverter(typeof(StrictStringEnumConverter<PlayBackRepeatMode>))]
        PlayBackRepeatMode Repeat) : PlayBackSettingRequest;
}
