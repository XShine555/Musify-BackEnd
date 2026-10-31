using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Settings;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record SettingsPlayBackOperation(IReadOnlyList<PlayBackSetting> Changes) : PlayBackOperation
    {
        [JsonIgnore]
        public override PlayBackCommandType Type => PlayBackCommandType.Settings;
    }
}
