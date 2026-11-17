using Musify.Domain.ValueObjects;

namespace Musify.Api.DataTransferObjects.Tracks
{
    public record ChangeTrackRequest(
        string Title,
        IReadOnlyCollection<Genre> Tags);
}
