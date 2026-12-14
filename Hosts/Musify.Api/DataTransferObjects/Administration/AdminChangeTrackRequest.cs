using System.Text.Json.Serialization;
using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminChangeTrackRequest(
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] long OwnerUserId,
        string Title,
        IReadOnlyCollection<Genre> Tags,
        string Reason);
}
