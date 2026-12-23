using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Settings
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(ShufflePlayBackSettingRequest), nameof(PlayBackSettingType.Shuffle))]
    [JsonDerivedType(typeof(RepeatPlayBackSettingRequest), nameof(PlayBackSettingType.Repeat))]
    [JsonDerivedType(typeof(AutoplayPlayBackSettingRequest), nameof(PlayBackSettingType.Autoplay))]
    public abstract record PlayBackSettingRequest
    {
        [JsonIgnore]
        public abstract PlayBackSettingType Type { get; }
    }
}
