using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Starts
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type") ]
    [JsonDerivedType(typeof(BeginningPlayBackStart), nameof(PlayBackStartType.Beginning)) ]
    [JsonDerivedType(typeof(TrackPlayBackStart), nameof(PlayBackStartType.Track)) ]
    [JsonDerivedType(typeof(SourceItemPlayBackStart), nameof(PlayBackStartType.SourceItem)) ]
    public abstract record PlayBackStart
    {
        [JsonIgnore]
        public abstract PlayBackStartType Type { get; }
    }
}
