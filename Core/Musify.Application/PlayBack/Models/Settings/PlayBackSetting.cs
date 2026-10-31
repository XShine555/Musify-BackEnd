using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Settings
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type") ]
    [JsonDerivedType(typeof(ShufflePlayBackSetting), nameof(PlayBackSettingType.Shuffle)) ]
    [JsonDerivedType(typeof(RepeatPlayBackSetting), nameof(PlayBackSettingType.Repeat)) ]
    public abstract record PlayBackSetting
    {
        [JsonIgnore]
        public abstract PlayBackSettingType Type { get; }
    }
}
