using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayBack.Models
{
    public sealed record PlayBackAutoplayTaste(
        IReadOnlyDictionary<Genre, double> ReferenceGenres,
        IReadOnlyList<long> ReferenceArtistUserIds,
        IReadOnlyList<Genre> PreferredGenres);
}
