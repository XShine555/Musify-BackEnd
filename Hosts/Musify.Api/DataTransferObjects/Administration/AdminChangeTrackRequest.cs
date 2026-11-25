using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Administration
{
    public record AdminChangeTrackRequest(
        string Title,
        IReadOnlyCollection<Genre> Tags,
        string Reason);
}
