using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackStateStore(IDatabase database)
    {
        public PlayBackState ReadProgressState(PlayBackSession session, PlayBackQueueEntry? currentEntry)
        {
            IReadOnlyList<QueueEntry> items = currentEntry == null
                ? Array.Empty<QueueEntry>()
                : [ToQueueEntry(currentEntry)];

            return ReadState(session, items, Array.Empty<Guid>());
        }

        public PlayBackState ReadState(
            PlayBackSession? session,
            IReadOnlyList<PlayBackQueueEntry> entries,
            IReadOnlyList<Guid> selectionTrackIds)
        {
            if (session == null)
                return new PlayBackState();

            IReadOnlyList<QueueEntry> items = entries.Count == 0
                ? Array.Empty<QueueEntry>()
                : entries.Select(ToQueueEntry).ToList();

            return ReadState(session, items, selectionTrackIds);
        }

        static PlayBackState ReadState(
            PlayBackSession session,
            IReadOnlyList<QueueEntry> items,
            IReadOnlyList<Guid> selectionTrackIds)
        {
            var context = ReadContext(session, selectionTrackIds);

            return new PlayBackState
            {
                Items = items.ToList(),
                CurrentEntryId = session.CurrentEntryId,
                Context = context,
                Shuffle = session.Shuffle,
                Repeat = session.Repeat,
                IsAutoplayEnabled = session.IsAutoplayEnabled,
                ActiveDeviceId = session.ActiveDeviceId,
                UpdatedAt = session.UpdatedAt,
                PositionSeconds = session.PositionSeconds,
                PositionRevision = session.PositionRevision,
                IsPlaying = session.IsPlaying
            };
        }

        public async Task<IReadOnlyList<Guid>> LoadSelectionTrackIdsAsync(
            PlayBackSession? session,
            CancellationToken cancellationToken)
        {
            if (session == null || session.ContextType != PlayBackContextKind.Selection)
                return Array.Empty<Guid>();

            return await database.PlayBackContextSelectionTracks
                .AsNoTracking()
                .Where(entry => entry.UserId == session.UserId)
                .OrderBy(entry => entry.Position)
                .Select(entry => entry.TrackId)
                .ToListAsync(cancellationToken);
        }

        public async Task UpdateContextAsync(
            PlayBackSession session,
            PlayBackContext? context,
            CancellationToken cancellationToken)
        {
            session.ContextId = null;
            session.ContextType = PlayBackContextKind.None;
            session.ContextLibrarySort = PlayBackLibrarySort.None;

            var existingSelectionTracks = await database.PlayBackContextSelectionTracks
                .Where(entry => entry.UserId == session.UserId)
                .OrderBy(entry => entry.Position)
                .ToListAsync(cancellationToken);

            if (context == null)
            {
                database.PlayBackContextSelectionTracks.RemoveRange(existingSelectionTracks);
                return;
            }

            session.ContextType = context.Type;
            switch (context.Type)
            {
                case PlayBackContextKind.Playlist:
                    session.ContextId = ((PlaylistPlayBackContext)context).Id;
                    break;
                case PlayBackContextKind.Album:
                    session.ContextId = ((AlbumPlayBackContext)context).Id;
                    break;
                case PlayBackContextKind.Mix:
                    session.ContextId = ((MixPlayBackContext)context).Id;
                    break;
                case PlayBackContextKind.Track:
                    session.ContextId = ((TrackPlayBackContext)context).Id;
                    break;
                case PlayBackContextKind.Library:
                    session.ContextLibrarySort = ((LibraryPlayBackContext)context).Sort;
                    break;
                case PlayBackContextKind.Selection:
                    SynchronizeSelectionTracks(
                        session.UserId,
                        existingSelectionTracks,
                        ((SelectionPlayBackContext)context).TrackIds);
                    return;
            }

            database.PlayBackContextSelectionTracks.RemoveRange(existingSelectionTracks);
        }

        void SynchronizeSelectionTracks(
            long userId,
            IReadOnlyList<PlayBackContextSelectionTrack> existingTracks,
            IReadOnlyList<Guid> trackIds)
        {
            for (var position = 0; position < trackIds.Count; position++)
            {
                if (position < existingTracks.Count)
                {
                    existingTracks[position].TrackId = trackIds[position];
                }
                else
                {
                    database.PlayBackContextSelectionTracks.Add(new PlayBackContextSelectionTrack
                    {
                        UserId = userId,
                        Position = position,
                        TrackId = trackIds[position]
                    });
                }
            }

            if (existingTracks.Count > trackIds.Count)
            {
                database.PlayBackContextSelectionTracks.RemoveRange(existingTracks.Skip(trackIds.Count));
            }
        }

        static PlayBackContext? ReadContext(
            PlayBackSession session,
            IReadOnlyList<Guid> selectionTrackIds)
        {
            return session.ContextType switch
            {
                PlayBackContextKind.None => null,
                PlayBackContextKind.Playlist when session.ContextId.HasValue =>
                    new PlaylistPlayBackContext(session.ContextId.Value),
                PlayBackContextKind.Album when session.ContextId.HasValue =>
                    new AlbumPlayBackContext(session.ContextId.Value),
                PlayBackContextKind.Mix when session.ContextId.HasValue =>
                    new MixPlayBackContext(session.ContextId.Value),
                PlayBackContextKind.Track when session.ContextId.HasValue =>
                    new TrackPlayBackContext(session.ContextId.Value),
                PlayBackContextKind.Favorites => new FavoritesPlayBackContext(),
                PlayBackContextKind.Library => new LibraryPlayBackContext(
                    session.ContextLibrarySort == PlayBackLibrarySort.None
                        ? PlayBackLibrarySort.Title
                        : session.ContextLibrarySort),
                PlayBackContextKind.Selection => new SelectionPlayBackContext(selectionTrackIds),
                _ => throw new InvalidOperationException("Stored PlayBack context fields are incomplete.")
            };
        }

        public void SynchronizeQueueEntries(
            long userId,
            List<PlayBackQueueEntry> existingEntries,
            IReadOnlyList<QueueEntry> currentEntries)
        {
            var existingById = existingEntries.ToDictionary(entry => entry.Id);

            for (var position = 0; position < currentEntries.Count; position++)
            {
                var currentEntry = currentEntries[position];

                if (existingById.Remove(currentEntry.Id, out var existingEntry))
                {
                    UpdateQueueEntry(existingEntry, currentEntry, position);
                }
                else
                {
                    database.PlayBackQueueEntries.Add(CreateQueueEntry(userId, currentEntry, position));
                }
            }

            foreach (var removedEntry in existingById.Values)
            {
                database.PlayBackQueueEntries.Remove(removedEntry);
            }
        }

        static PlayBackQueueEntry CreateQueueEntry(long userId, QueueEntry entry, int position)
        {
            return new PlayBackQueueEntry
            {
                Id = entry.Id,
                UserId = userId,
                TrackId = entry.TrackId,
                SourceItemId = entry.SourceItemId,
                OriginalOrder = entry.OriginalOrder,
                Origin = entry.Origin,
                IsPriority = entry.Section == PlayBackQueueSection.Manual,
                Section = entry.Section,
                IsPlayed = entry.IsPlayed,
                Position = position
            };
        }

        static void UpdateQueueEntry(PlayBackQueueEntry target, QueueEntry source, int position)
        {
            target.TrackId = source.TrackId;
            target.SourceItemId = source.SourceItemId;
            target.OriginalOrder = source.OriginalOrder;
            target.Origin = source.Origin;
            target.IsPriority = source.Section == PlayBackQueueSection.Manual;
            target.Section = source.Section;
            target.IsPlayed = source.IsPlayed;
            target.Position = position;
        }

        static QueueEntry ToQueueEntry(PlayBackQueueEntry entry)
        {
            return new QueueEntry(
                entry.Id,
                entry.TrackId,
                entry.SourceItemId,
                entry.OriginalOrder,
                entry.Origin)
            {
                Section = entry.Section,
                IsPlayed = entry.IsPlayed
            };
        }

        public PlayBackSession CreateSession(long userId)
        {
            var session = new PlayBackSession { UserId = userId };
            database.PlayBackSessions.Add(session);
            return session;
        }

        public void UpdateSession(PlayBackSession session, PlayBackState state)
        {
            var updatedAt = state.UpdatedAt
                ?? throw new InvalidOperationException("Playback state must have a command timestamp before it is persisted.");

            session.Version++;
            session.CurrentEntryId = state.CurrentEntryId;

            session.Shuffle = state.Shuffle;
            session.Repeat = state.Repeat;
            session.IsAutoplayEnabled = state.IsAutoplayEnabled;
            session.ActiveDeviceId = state.ActiveDeviceId;
            session.UpdatedAt = updatedAt;
            session.PositionSeconds = state.PositionSeconds;
            session.PositionRevision = state.PositionRevision;
            session.IsPlaying = state.IsPlaying;

            session.EnsureValidState();
        }
    }
}
