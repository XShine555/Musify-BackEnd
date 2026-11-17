using Musify.Domain.ValueObjects;

namespace Musify.Application.Genres
{
    public record GenreResponse(Genre Genre, int TrackCount);
}
