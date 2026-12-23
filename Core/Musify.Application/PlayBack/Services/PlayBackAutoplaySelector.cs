using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Extensions;
using Musify.Application.PlayBack.Models;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayBack.Services
{
    /// <summary>Picks catalog tracks that resemble the reference tracks, preferring what the user likes.</summary>
    public sealed class PlayBackAutoplaySelector(IDatabase database, TimeProvider timeProvider)
    {
        const int MaximumReferenceGenres = 3;

        const int MaximumReferenceArtists = 10;

        const int MaximumPreferredGenres = 5;

        const int MaximumTasteTracks = 200;

        const int CandidatesPerSelectedTrack = 5;

        const int MaximumConsecutiveTracksPerArtist = 2;

        const double GenreWeight = 3;

        const double ArtistWeight = 1;

        const double LikeWeight = 1;

        const double PreferredGenreWeight = 0.75;

        const double RecentListenPenalty = 1.5;

        static readonly TimeSpan _recentListenWindow = TimeSpan.FromHours(24);

        public async Task<IReadOnlyList<Guid>> SelectAsync(
            long userId,
            Guid[] referenceTrackIds,
            Guid[] excludedTrackIds,
            int count,
            CancellationToken cancellationToken)
        {
            var taste = await LoadTasteAsync(userId, referenceTrackIds, cancellationToken);
            var candidateIds = await FindCandidateIdsAsync(userId, taste, excludedTrackIds, count, cancellationToken);
            var candidates = await LoadCandidatesAsync(userId, candidateIds, cancellationToken);
            var recentListenThreshold = timeProvider.GetUtcNow().UtcDateTime - _recentListenWindow;

            var rankedCandidates = candidates
                .OrderByDescending(candidate => Score(candidate, taste, recentListenThreshold))
                .ToList();

            return TakeVaried(rankedCandidates, count);
        }

        async Task<PlayBackAutoplayTaste> LoadTasteAsync(
            long userId,
            Guid[] referenceTrackIds,
            CancellationToken cancellationToken)
        {
            var referenceGenres = await CountGenresAsync(referenceTrackIds, MaximumReferenceGenres, cancellationToken);
            var referenceGenreTotal = (double)referenceGenres.Sum(genre => genre.Count);

            var ownerUserIds = await database.Tracks
                .AsNoTracking()
                .Where(track => referenceTrackIds.Contains(track.Id))
                .GroupBy(track => track.OwnerUserId)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key)
                .Select(group => group.Key)
                .Take(MaximumReferenceArtists)
                .ToListAsync(cancellationToken);

            var coAuthorUserIds = await database.TrackCoAuthors
                .AsNoTracking()
                .Where(coAuthor => referenceTrackIds.Contains(coAuthor.TrackId)
                    && coAuthor.Status == CoAuthorStatus.Accepted)
                .Select(coAuthor => coAuthor.UserId)
                .Distinct()
                .OrderBy(coAuthorUserId => coAuthorUserId)
                .Take(MaximumReferenceArtists)
                .ToListAsync(cancellationToken);

            var likedTrackIds = await database.TrackLikes
                .AsNoTracking()
                .Where(like => like.UserId == userId)
                .OrderByDescending(like => like.CreatedAt)
                .Select(like => like.TrackId)
                .Take(MaximumTasteTracks)
                .ToListAsync(cancellationToken);

            var listenedTrackIds = await database.ListeningHistories
                .AsNoTracking()
                .Where(history => history.UserId == userId && history.IsCounted)
                .OrderByDescending(history => history.ListenedAt)
                .Select(history => history.TrackId)
                .Take(MaximumTasteTracks)
                .ToListAsync(cancellationToken);

            var preferredGenres = await CountGenresAsync(
                likedTrackIds.Union(listenedTrackIds).ToArray(),
                MaximumPreferredGenres,
                cancellationToken);

            return new PlayBackAutoplayTaste(
                referenceGenres.ToDictionary(genre => genre.Genre, genre => genre.Count / referenceGenreTotal),
                ownerUserIds.Union(coAuthorUserIds).ToArray(),
                preferredGenres.Select(genre => genre.Genre).ToArray());
        }

        sealed record GenreCount(Genre Genre, int Count);

        async Task<List<GenreCount>> CountGenresAsync(
            Guid[] trackIds,
            int maximumGenres,
            CancellationToken cancellationToken)
        {
            if (trackIds.Length == 0)
                return [];

            return await database.TrackTags
                .AsNoTracking()
                .Where(tag => trackIds.Contains(tag.TrackId))
                .GroupBy(tag => tag.Tag)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key)
                .Select(group => new GenreCount(group.Key, group.Count()))
                .Take(maximumGenres)
                .ToListAsync(cancellationToken);
        }

        async Task<Guid[]> FindCandidateIdsAsync(
            long userId,
            PlayBackAutoplayTaste taste,
            Guid[] excludedTrackIds,
            int count,
            CancellationToken cancellationToken)
        {
            var poolSize = count * CandidatesPerSelectedTrack;
            var referenceGenres = taste.ReferenceGenres.Keys.ToArray();
            var artistUserIds = taste.ReferenceArtistUserIds;
            var preferredGenres = taste.PreferredGenres;

            var availableTracks = database.Tracks
                .AsNoTracking()
                .WherePlayable()
                .Where(track => !excludedTrackIds.Contains(track.Id));

            var sameGenreTracks = availableTracks
                .Where(track => track.Tags.Any(tag => referenceGenres.Contains(tag.Tag)));

            var sameArtistTracks = availableTracks
                .Where(track => artistUserIds.Contains(track.OwnerUserId)
                    || track.CoAuthors.Any(coAuthor => coAuthor.Status == CoAuthorStatus.Accepted
                        && artistUserIds.Contains(coAuthor.UserId)));

            var preferredTracks = availableTracks
                .Where(track => database.TrackLikes.Any(like => like.UserId == userId && like.TrackId == track.Id)
                    || track.Tags.Any(tag => preferredGenres.Contains(tag.Tag)));

            var candidateIds = new HashSet<Guid>();
            foreach (var pool in new[] { sameGenreTracks, sameArtistTracks, preferredTracks, availableTracks })
            {
                candidateIds.UnionWith(await SampleAsync(pool, poolSize, cancellationToken));
            }

            return candidateIds.ToArray();
        }

        static async Task<List<Guid>> SampleAsync(
            IQueryable<Track> tracks,
            int count,
            CancellationToken cancellationToken) =>
            await tracks
                .OrderBy(track => EF.Functions.Random())
                .Select(track => track.Id)
                .Take(count)
                .ToListAsync(cancellationToken);

        async Task<List<PlayBackAutoplayCandidate>> LoadCandidatesAsync(
            long userId,
            Guid[] trackIds,
            CancellationToken cancellationToken)
        {
            if (trackIds.Length == 0)
                return [];

            return await database.Tracks
                .AsNoTracking()
                .Where(track => trackIds.Contains(track.Id))
                .Select(track => new PlayBackAutoplayCandidate(
                    track.Id,
                    track.OwnerUserId,
                    track.CoAuthors
                        .Where(coAuthor => coAuthor.Status == CoAuthorStatus.Accepted)
                        .Select(coAuthor => coAuthor.UserId)
                        .ToList(),
                    track.Tags.Select(tag => tag.Tag).ToList(),
                    database.TrackLikes.Any(like => like.UserId == userId && like.TrackId == track.Id),
                    database.ListeningHistories
                        .Where(history => history.UserId == userId && history.TrackId == track.Id)
                        .Max(history => (DateTime?)history.ListenedAt)))
                .ToListAsync(cancellationToken);
        }

        static double Score(
            PlayBackAutoplayCandidate candidate,
            PlayBackAutoplayTaste taste,
            DateTime recentListenThreshold)
        {
            var score = Random.Shared.NextDouble();

            score += GenreWeight * candidate.Genres.Sum(genre => taste.ReferenceGenres.GetValueOrDefault(genre));

            if (candidate.CoAuthorUserIds.Append(candidate.OwnerUserId).Any(taste.ReferenceArtistUserIds.Contains))
                score += ArtistWeight;

            if (candidate.IsLiked)
                score += LikeWeight;

            if (candidate.Genres.Any(taste.PreferredGenres.Contains))
                score += PreferredGenreWeight;

            if (candidate.LastListenedAt >= recentListenThreshold)
                score -= RecentListenPenalty;

            return score;
        }

        static List<Guid> TakeVaried(List<PlayBackAutoplayCandidate> rankedCandidates, int count)
        {
            var selectedCandidates = new List<PlayBackAutoplayCandidate>();

            while (selectedCandidates.Count < count && rankedCandidates.Count > 0)
            {
                var latestOwnerUserIds = selectedCandidates
                    .TakeLast(MaximumConsecutiveTracksPerArtist)
                    .Select(candidate => candidate.OwnerUserId)
                    .ToArray();
                var isArtistRepeated = latestOwnerUserIds.Length == MaximumConsecutiveTracksPerArtist
                    && latestOwnerUserIds.Distinct().Count() == 1;
                var nextIndex = isArtistRepeated
                    ? rankedCandidates.FindIndex(candidate => candidate.OwnerUserId != latestOwnerUserIds[0])
                    : 0;

                nextIndex = Math.Max(0, nextIndex);
                selectedCandidates.Add(rankedCandidates[nextIndex]);
                rankedCandidates.RemoveAt(nextIndex);
            }

            return selectedCandidates.Select(candidate => candidate.TrackId).ToList();
        }
    }
}
