using System.Text.Json.Serialization;
using Musify.Application.Serialization;

namespace Musify.Application.PlayBack.Models.Enums
{
    [JsonConverter(typeof(StrictStringEnumConverter<RepeatMode>)) ]
    public enum RepeatMode
    {
        Off = 0,
        Track = 1
    }
}
