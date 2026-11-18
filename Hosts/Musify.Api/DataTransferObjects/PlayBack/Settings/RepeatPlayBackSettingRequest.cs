using System.Text.Json.Serialization;
using Musify.Api.Serialization;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.DataTransferObjects.PlayBack.Settings
{
    public sealed record RepeatPlayBackSettingRequest(
        [property: JsonConverter(typeof(StrictStringEnumConverter<PlayBackRepeatMode>))]
        PlayBackRepeatMode Repeat) : PlayBackSettingRequest
    {
        [JsonIgnore]
        public override PlayBackSettingType Type => PlayBackSettingType.Repeat;
    }
}
