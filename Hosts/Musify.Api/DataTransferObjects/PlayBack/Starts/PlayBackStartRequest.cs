using System.Text.Json.Serialization;

namespace Musify.Api.DataTransferObjects.PlayBack.Starts
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(BeginningPlayBackStartRequest), "Beginning")]
    [JsonDerivedType(typeof(TrackPlayBackStartRequest), "Track")]
    [JsonDerivedType(typeof(SourceItemPlayBackStartRequest), "SourceItem")]
    public abstract record PlayBackStartRequest;
}
