namespace Musify.Domain.ValueObjects
{
    public static class GenreCompatibility
    {
        static readonly HashSet<GenreConflict> _incompatiblePairs = BuildIncompatiblePairs();

        static HashSet<GenreConflict> BuildIncompatiblePairs()
        {
            var pairs = new HashSet<GenreConflict>();

            void Add(Genre a, Genre b)
            {
                pairs.Add(new GenreConflict(a, b));
                pairs.Add(new GenreConflict(b, a));
            }

            var intense = new[] { Genre.Metal, Genre.Punk, Genre.PunkRock, Genre.Dubstep, Genre.DrumAndBass };
            var mellow = new[] { Genre.Classical, Genre.Orchestral, Genre.Ambient, Genre.DarkAmbient, Genre.Lofi };

            foreach (var intenseGenre in intense)
            {
                foreach (var mellowGenre in mellow)
                {
                    Add(intenseGenre, mellowGenre);
                }
            }

            return pairs;
        }

        public static bool AreCompatible(Genre a, Genre b) =>
            a == b || !_incompatiblePairs.Contains(new GenreConflict(a, b));

        public static IReadOnlyCollection<GenreConflict> FindConflicts(IEnumerable<Genre> tags)
        {
            var distinctTags = tags.Distinct().ToList();
            var conflicts = new List<GenreConflict>();

            for (var i = 0; i < distinctTags.Count; i++)
            {
                for (var j = i + 1; j < distinctTags.Count; j++)
                {
                    if (!AreCompatible(distinctTags[i], distinctTags[j]))
                    {
                        conflicts.Add(new GenreConflict(distinctTags[i], distinctTags[j]));
                    }
                }
            }

            return conflicts;
        }
    }
}
