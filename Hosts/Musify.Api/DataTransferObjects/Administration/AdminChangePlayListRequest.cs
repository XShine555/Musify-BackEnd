using System.Text.Json.Serialization;
using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminChangePlayListRequest(
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] long OwnerUserId,
        string Name,
        string? Description,
        PlaylistVisibility Visibility,
        IReadOnlyList<Guid> TrackIds,
        string Reason);
}
