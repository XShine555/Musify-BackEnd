using System.Text.Json.Serialization;
using Musify.Application.Serialization;

namespace Musify.Application.PlayBack.Models.Enums
{
    [JsonConverter(typeof(StrictStringEnumConverter<PlayBackStartType>)) ]
    public enum PlayBackStartType
    {
        Beginning = 0,
        Track = 1,
        SourceItem = 2
    }
}
