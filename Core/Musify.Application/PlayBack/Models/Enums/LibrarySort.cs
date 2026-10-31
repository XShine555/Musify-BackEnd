using System.Text.Json.Serialization;
using Musify.Application.Serialization;

namespace Musify.Application.PlayBack.Models.Enums
{
    [JsonConverter(typeof(StrictStringEnumConverter<LibrarySort>)) ]
    public enum LibrarySort
    {
        None = 0,
        Title = 1,
        Newest = 2
    }
}
