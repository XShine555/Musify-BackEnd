using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Extensions;
using Musify.Application.PlayBack.Models;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    /// <summary>Appends similar tracks when few entries remain, so playback continues after the context ends.</summary>
    public sealed class PlayBackAutoplayRefiller(
        IDatabase database,
        PlayBackAutoplaySelector selector,
        PlayBackConfiguration configuration)
    {
        const int MaximumReferenceTracks = 100;

        const int MaximumRecentTracks = 50;

        public async Task RefillAsync(
            long userId,
            PlayBackState state,
            bool startsNewContext,
            CancellationToken cancellationToken)
        {
            var needsTracks = NeedsTracks(state);
            if (!needsTracks && !startsNewContext)
                return;

            var storedTracks = await database.PlayBackAutoplayTracks
                .Where(suggested => suggested.UserId == userId)
                .OrderBy(suggested => suggested.Sequence)
                .ToListAsync(cancellationToken);

            IReadOnlyCollection<Guid> suggestedTrackIds = startsNewContext
                ? []
                : storedTracks.Select(suggested => suggested.TrackId).ToArray();

            if (needsTracks)
                suggestedTrackIds = await AppendTracksAsync(userId, state, suggestedTrackIds, cancellationToken);

            SynchronizeSuggestedTracks(userId, storedTracks, suggestedTrackIds);
        }

        bool NeedsTracks(PlayBackState state) =>
            configuration.AutoplayEnabled
            && state.IsAutoplayEnabled
            && state.CurrentEntryId.HasValue
            && PlayBackQueueOrder.CountUpcoming(state) < configuration.AutoplayLowWaterMark;

        async Task<IReadOnlyCollection<Guid>> AppendTracksAsync(
            long userId,
            PlayBackState state,
            IReadOnlyCollection<Guid> suggestedTrackIds,
            CancellationToken cancellationToken)
        {
            var referenceTrackIds = GetReferenceTrackIds(state);
            var queuedTrackIds = state.Items.Select(entry => entry.TrackId);

            var newTrackIds = await selector.SelectAsync(
                userId,
                referenceTrackIds,
                suggestedTrackIds.Union(queuedTrackIds).ToArray(),
                configuration.AutoplayBatchSize,
                cancellationToken);

            AppendEntries(state, newTrackIds);

            if (!NeedsTracks(state))
                return suggestedTrackIds.Concat(newTrackIds).ToArray();

            // The catalog has no unheard tracks left: repeat it, leaving out what is queued or was just played.
            var heldTrackIds = await GetHeldTrackIdsAsync(state, cancellationToken);
            var repeatedTrackIds = await selector.SelectAsync(
                userId,
                referenceTrackIds,
                heldTrackIds,
                configuration.AutoplayBatchSize,
                cancellationToken);

            AppendEntries(state, repeatedTrackIds);

            return heldTrackIds.Concat(repeatedTrackIds).ToArray();
        }

        static Guid[] GetReferenceTrackIds(PlayBackState state)
        {
            var contextTrackIds = state.Items
                .Where(entry => entry.Section == PlayBackQueueSection.Context)
                .Select(entry => entry.TrackId)
                .Distinct()
                .ToArray();

            if (contextTrackIds.Length == 0)
                return [state.Items[state.FindEntryIndex(state.CurrentEntryId)].TrackId];

            var step = (contextTrackIds.Length + MaximumReferenceTracks - 1) / MaximumReferenceTracks;

            return contextTrackIds.Where((_, index) => index % step == 0).ToArray();
        }

        async Task<Guid[]> GetHeldTrackIdsAsync(PlayBackState state, CancellationToken cancellationToken)
        {
            var playableTrackCount = await database.Tracks
                .AsNoTracking()
                .WherePlayable()
                .CountAsync(cancellationToken);
            var heldTrackCount = Math.Min(MaximumRecentTracks, playableTrackCount / 2);
            var recentTrackCount = Math.Max(0, heldTrackCount - 1);

            var currentIndex = state.FindEntryIndex(state.CurrentEntryId);
            var recentTrackIds = state.Items
                .Take(currentIndex)
                .Where(entry => entry.IsPlayed)
                .Reverse()
                .Select(entry => entry.TrackId)
                .Distinct()
                .Take(recentTrackCount);

            var heldTrackIds = state.Items
                .Skip(currentIndex)
                .Select(entry => entry.TrackId)
                .Union(recentTrackIds)
                .ToArray();

            // The queue keeps deleted tracks, but a suggested track must exist to be stored.
            var existingTrackIds = await database.Tracks
                .AsNoTracking()
                .Where(track => heldTrackIds.Contains(track.Id))
                .Select(track => track.Id)
                .ToListAsync(cancellationToken);

            return heldTrackIds.Intersect(existingTrackIds).ToArray();
        }

        static void AppendEntries(PlayBackState state, IReadOnlyList<Guid> trackIds)
        {
            var firstOriginalOrder = state.Items.Max(entry => entry.OriginalOrder) + 1;

            state.Items.AddRange(trackIds.Select((trackId, offset) =>
                new QueueEntry(Guid.NewGuid(), trackId, null, firstOriginalOrder + offset, PlayBackEntryOrigin.Track)
                {
                    Section = PlayBackQueueSection.Autoplay
                }));
        }

        void SynchronizeSuggestedTracks(
            long userId,
            IReadOnlyList<PlayBackAutoplayTrack> storedTracks,
            IReadOnlyCollection<Guid> suggestedTrackIds)
        {
            var storedByTrackId = storedTracks.ToDictionary(stored => stored.TrackId);
            var sequence = 0L;

            foreach (var trackId in suggestedTrackIds)
            {
                if (storedByTrackId.Remove(trackId, out var stored))
                {
                    stored.Sequence = sequence++;
                }
                else
                {
                    database.PlayBackAutoplayTracks.Add(new PlayBackAutoplayTrack
                    {
                        UserId = userId,
                        TrackId = trackId,
                        Sequence = sequence++
                    });
                }
            }

            database.PlayBackAutoplayTracks.RemoveRange(storedByTrackId.Values);
        }
    }
}
