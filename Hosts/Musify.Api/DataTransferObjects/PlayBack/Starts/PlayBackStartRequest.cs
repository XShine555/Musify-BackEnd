using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Starts
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type") ]
    [JsonDerivedType(typeof(BeginningPlayBackStartRequest), nameof(PlayBackStartType.Beginning)) ]
    [JsonDerivedType(typeof(TrackPlayBackStartRequest), nameof(PlayBackStartType.Track)) ]
    [JsonDerivedType(typeof(SourceItemPlayBackStartRequest), nameof(PlayBackStartType.SourceItem)) ]
    public abstract record PlayBackStartRequest
    {
        [JsonIgnore]
        public abstract PlayBackStartType Type { get; }
    }
}
