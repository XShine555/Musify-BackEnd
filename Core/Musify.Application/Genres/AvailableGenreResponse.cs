using Musify.Domain.ValueObjects;

namespace Musify.Application.Genres
{
    public record AvailableGenreResponse(Genre Genre, IReadOnlyList<Genre> IncompatibleWith);
}
