using System.Data;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Responses;
using Musify.Domain.Entities.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackSnapshotReader(
        IDatabase database,
        PlayBackStateStore stateStore,
        PlayBackContextTitleReader contextTitleReader)
    {
        public async Task<PlayBackSnapshot> GetAsync(long userId, CancellationToken cancellationToken)
        {
            await using var transaction = await database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                cancellationToken);

            var session = await database.PlayBackSessions
                .AsNoTracking()
                .SingleOrDefaultAsync(session => session.UserId == userId, cancellationToken);

            if (session == null)
            {
                await transaction.CommitAsync(cancellationToken);
                return new PlayBackSnapshot(0, new PlayBackState(), Array.Empty<QueueTrack>(), ContextTitle: null);
            }

            var entries = await database.PlayBackQueueEntries
                .AsNoTracking()
                .Where(entry => entry.UserId == userId)
                .OrderBy(entry => entry.Position)
                .ToListAsync(cancellationToken);

            var selectionTrackIds = await stateStore.LoadSelectionTrackIdsAsync(session, cancellationToken);
            var snapshot = await CreateSnapshotAsync(session, entries, selectionTrackIds, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return snapshot;
        }

        async Task<PlayBackSnapshot> CreateSnapshotAsync(
            PlayBackSession session,
            IReadOnlyList<PlayBackQueueEntry> entries,
            IReadOnlyList<Guid> selectionTrackIds,
            CancellationToken cancellationToken)
        {
            var state = stateStore.ReadState(session, entries, selectionTrackIds);
            var contextTitle = await contextTitleReader.ReadAsync(session.UserId, state.Context, cancellationToken);

            if (state.Items.Count == 0)
                return new PlayBackSnapshot(session.Version, state, Array.Empty<QueueTrack>(), contextTitle);

            var trackIds = state.Items.Select(item => item.TrackId).Distinct().ToArray();

            var tracks = await database.Tracks
                .AsNoTracking()
                .Where(track => trackIds.Contains(track.Id))
                .Select(track => new QueueTrack(
                    track.Id,
                    track.Title,
                    track.Owner.Name,
                    track.OwnerUserId,
                    track.DurationSeconds))
                .ToListAsync(cancellationToken);

            return new PlayBackSnapshot(session.Version, state, tracks, contextTitle);
        }
    }
}
