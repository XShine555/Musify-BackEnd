using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Settings
{
    public sealed record RepeatPlayBackSetting(RepeatMode Repeat) : PlayBackSetting
    {
        [JsonIgnore]
        public override PlayBackSettingType Type => PlayBackSettingType.Repeat;
    }
}
