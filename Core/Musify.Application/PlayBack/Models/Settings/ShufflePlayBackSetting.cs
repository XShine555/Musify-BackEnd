using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Settings
{
    public sealed record ShufflePlayBackSetting(bool Shuffle) : PlayBackSetting
    {
        [JsonIgnore]
        public override PlayBackSettingType Type => PlayBackSettingType.Shuffle;
    }
}
