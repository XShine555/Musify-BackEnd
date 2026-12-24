using System.Text.Json.Serialization;
using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Administration
{
    // IsExplicit came later: clients that do not send it leave the flag as it is, instead of clearing it.
    public record AdminChangeTrackRequest(
        [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] long OwnerUserId,
        string Title,
        IReadOnlyCollection<Genre> Tags,
        string Reason,
        bool? IsExplicit = null);
}
