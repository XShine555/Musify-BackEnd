using System.Text.Json.Serialization;

namespace Musify.Api.DataTransferObjects.PlayBack.Settings
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(ShufflePlayBackSettingRequest), "Shuffle")]
    [JsonDerivedType(typeof(RepeatPlayBackSettingRequest), "Repeat")]
    [JsonDerivedType(typeof(AutoplayPlayBackSettingRequest), "Autoplay")]
    public abstract record PlayBackSettingRequest;
}
