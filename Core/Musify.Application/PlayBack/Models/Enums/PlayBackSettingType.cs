using System.Text.Json.Serialization;
using Musify.Application.Serialization;

namespace Musify.Application.PlayBack.Models.Enums
{
    [JsonConverter(typeof(StrictStringEnumConverter<PlayBackSettingType>)) ]
    public enum PlayBackSettingType
    {
        Shuffle = 0,
        Repeat = 1
    }
}
