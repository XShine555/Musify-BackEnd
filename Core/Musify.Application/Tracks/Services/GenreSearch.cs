using System.Text.RegularExpressions;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks.Services
{
    /// <summary>Finds the genres a word typed in the search box refers to.</summary>
    public static partial class GenreSearch
    {
        const int MinimumTermLength = 2;

        static readonly (Genre Genre, string[] Keys)[] _genres = Enum.GetValues<Genre>()
            .Select(genre => (genre, CreateKeys(genre.ToString())))
            .ToArray();

        /// <summary>
        /// A genre matches when its whole name or one of its words starts with the term, ignoring case,
        /// spaces and punctuation, so "hip-hop", "r&amp;b" and "rock" work as they are written.
        /// </summary>
        public static List<Genre> Match(string term)
        {
            var key = Simplify(term);
            if (key.Length < MinimumTermLength)
                return [];

            return _genres
                .Where(genre => genre.Keys.Any(candidate => candidate.StartsWith(key, StringComparison.Ordinal)))
                .Select(genre => genre.Genre)
                .ToList();
        }

        static string[] CreateKeys(string name) =>
            WordBoundary().Split(name)
                .Append(name)
                .Select(Simplify)
                .ToArray();

        static string Simplify(string value) =>
            new string(value.Replace("&", "n").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

        [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
        private static partial Regex WordBoundary();
    }
}
