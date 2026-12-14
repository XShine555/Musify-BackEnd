using System.Text.Json.Serialization;

namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminChangeAlbumRequest(
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] long OwnerUserId,
        string Title,
        string? Description,
        int? ReleaseYear,
        IReadOnlyList<Guid> TrackIds,
        string Reason);
}
