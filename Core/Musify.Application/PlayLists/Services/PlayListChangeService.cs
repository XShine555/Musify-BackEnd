using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists.Services
{
    public static class PlayListChangeService
    {
        public const string TrackIdsKey = "TrackIds";

        public static void ApplyDetails(
            PlayList playList,
            string name,
            string? description,
            PlaylistVisibility visibility)
        {
            var trimmedName = name.Trim();

            playList.Name = trimmedName;
            playList.NormalizedName = trimmedName.ToUpperInvariant();
            playList.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            playList.Visibility = visibility;
        }

        public static async Task<ValidationFailed?> ReplaceTracksAsync(
            IDatabase database,
            TimeProvider timeProvider,
            PlayList playList,
            IReadOnlyList<Guid> trackIds,
            CancellationToken cancellationToken)
        {
            if (trackIds.Distinct().Count() != trackIds.Count)
                return TrackIdsFailure("The track list contains duplicated tracks.");

            var activeTrackIds = await database.Tracks
                .AsNoTracking()
                .Where(track => trackIds.Contains(track.Id) && track.LifeCycleStatus == LifeCycleStatus.Active)
                .Select(track => track.Id)
                .ToListAsync(cancellationToken);
            var activeTrackIdSet = activeTrackIds.ToHashSet();
            foreach (var trackId in trackIds)
            {
                if (!activeTrackIdSet.Contains(trackId))
                    return TrackIdsFailure($"Track {trackId} not found");
            }

            var currentLinks = await database.PlayListHasTracks
                .Where(link => link.PlayListId == playList.Id)
                .ToListAsync(cancellationToken);
            var keptTrackIdSet = trackIds.ToHashSet();
            var keptLinks = new Dictionary<Guid, PlayListHasTrack>();
            foreach (var link in currentLinks)
            {
                if (keptTrackIdSet.Contains(link.TrackId) && keptLinks.TryAdd(link.TrackId, link))
                    continue;

                database.PlayListHasTracks.Remove(link);
            }

            var addedAt = timeProvider.GetUtcNow().UtcDateTime;
            for (var position = 0; position < trackIds.Count; position++)
            {
                if (keptLinks.TryGetValue(trackIds[position], out var link))
                {
                    link.Position = position;
                    continue;
                }

                database.PlayListHasTracks.Add(new PlayListHasTrack
                {
                    AddedAt = addedAt,
                    PlayListId = playList.Id,
                    TrackId = trackIds[position],
                    Position = position
                });
            }

            return null;
        }

        static ValidationFailed TrackIdsFailure(string description) =>
            new ValidationFailed([new ValidationIssue(TrackIdsKey, description)]);
    }
}
