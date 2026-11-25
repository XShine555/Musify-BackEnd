using System.Text.Json.Serialization;

namespace Musify.Api.DataTransferObjects.CoAuthors
{
    public record InviteCoAuthorRequest(
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] long UserId);
}
