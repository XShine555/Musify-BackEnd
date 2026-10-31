using System.Text.Json.Serialization;
using Musify.Application.Serialization;

namespace Musify.Application.PlayBack.Models.Enums
{
    [JsonConverter(typeof(StrictStringEnumConverter<QueuePlacement>)) ]
    public enum QueuePlacement
    {
        None = 0,
        Next = 1,
        End = 2
    }
}
