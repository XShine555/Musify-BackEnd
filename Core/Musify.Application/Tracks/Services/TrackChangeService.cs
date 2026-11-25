using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks.Services
{
    public static class TrackChangeService
    {
        public const int TitleMaxLength = 200;

        public static ValidationFailed? Validate(string title, IReadOnlyCollection<Genre> tags)
        {
            if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > TitleMaxLength)
                return new ValidationFailed($"A title of up to {TitleMaxLength} characters is required.");

            if (tags == null || tags.Any(tag => !Enum.IsDefined(tag)))
                return new ValidationFailed("Valid genres are required.");

            var distinctTags = tags.Distinct().ToList();
            if (distinctTags.Count == 0)
                return new ValidationFailed("At least one tag is required.");

            var conflicts = GenreCompatibility.FindConflicts(distinctTags);
            if (conflicts.Count > 0)
            {
                var conflict = conflicts.First();
                return new ValidationFailed($"Tags '{conflict.First}' and '{conflict.Second}' are not compatible.");
            }

            return null;
        }

        public static async Task ApplyAsync(
            IDatabase database,
            Track track,
            string title,
            IReadOnlyCollection<Genre> tags,
            CancellationToken cancellationToken)
        {
            var trimmedTitle = title.Trim();
            track.Title = trimmedTitle;
            track.NormalizedTitle = trimmedTitle.ToUpperInvariant();

            database.TrackTags.RemoveRange(track.Tags);
            track.Tags.Clear();
            foreach (var tag in tags.Distinct())
            {
                var trackTag = new TrackTag { TrackId = track.Id, Tag = tag };
                await database.TrackTags.AddAsync(trackTag, cancellationToken);
            }
        }
    }
}
