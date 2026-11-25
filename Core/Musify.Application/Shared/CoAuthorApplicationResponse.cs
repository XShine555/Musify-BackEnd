using System.Text.Json.Serialization;

namespace Musify.Application.Shared
{
    public record CoAuthorApplicationResponse(
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
        long UserId,
        string Name);
}
