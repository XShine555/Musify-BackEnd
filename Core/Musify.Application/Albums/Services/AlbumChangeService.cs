using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Albums;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums.Services
{
    public static class AlbumChangeService
    {
        public const string TrackIdsKey = "TrackIds";

        public static void ApplyDetails(Album album, string title, string? description, int? releaseYear)
        {
            var trimmedTitle = title.Trim();

            album.Title = trimmedTitle;
            album.NormalizedTitle = trimmedTitle.ToUpperInvariant();
            album.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
            album.ReleaseYear = releaseYear;
        }

        public static async Task<ValidationFailed?> ReplaceTracksAsync(
            IDatabase database,
            TimeProvider timeProvider,
            Album album,
            IReadOnlyList<Guid> trackIds,
            CancellationToken cancellationToken)
        {
            if (trackIds.Distinct().Count() != trackIds.Count)
                return TrackIdsFailure("The track list contains duplicated tracks.");

            var tracks = await database.Tracks
                .AsNoTracking()
                .Where(track => trackIds.Contains(track.Id) && track.LifeCycleStatus == LifeCycleStatus.Active)
                .Select(track => new { track.Id, track.OwnerUserId })
                .ToListAsync(cancellationToken);
            var ownerByTrackId = tracks.ToDictionary(track => track.Id, track => track.OwnerUserId);
            foreach (var trackId in trackIds)
            {
                if (!ownerByTrackId.TryGetValue(trackId, out var trackOwnerUserId))
                    return TrackIdsFailure($"Track {trackId} not found");

                if (trackOwnerUserId != album.OwnerUserId)
                    return TrackIdsFailure($"Track {trackId} does not belong to the album owner {album.OwnerUserId}");
            }

            var currentLinks = await database.AlbumHasTracks
                .Where(link => link.AlbumId == album.Id)
                .ToListAsync(cancellationToken);
            var keptTrackIdSet = trackIds.ToHashSet();
            var keptLinks = new Dictionary<Guid, AlbumHasTrack>();
            foreach (var link in currentLinks)
            {
                if (keptTrackIdSet.Contains(link.TrackId) && keptLinks.TryAdd(link.TrackId, link))
                    continue;

                database.AlbumHasTracks.Remove(link);
            }

            var addedAt = timeProvider.GetUtcNow().UtcDateTime;
            for (var index = 0; index < trackIds.Count; index++)
            {
                var trackNumber = index + 1;
                if (keptLinks.TryGetValue(trackIds[index], out var link))
                {
                    link.TrackNumber = trackNumber;
                    continue;
                }

                database.AlbumHasTracks.Add(new AlbumHasTrack
                {
                    AddedAt = addedAt,
                    AlbumId = album.Id,
                    TrackId = trackIds[index],
                    TrackNumber = trackNumber
                });
            }

            return null;
        }

        static ValidationFailed TrackIdsFailure(string description) =>
            new ValidationFailed([new ValidationIssue(TrackIdsKey, description)]);
    }
}
