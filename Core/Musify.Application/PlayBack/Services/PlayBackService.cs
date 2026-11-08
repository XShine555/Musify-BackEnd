using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Responses;
using Musify.Domain.Entities;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackService(
        IDatabase database,
        PlayBackContextResolver resolver,
        IEventBus eventBus)
    {
        static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            AllowOutOfOrderMetadataProperties = true
        };

        public async Task<PlayBackSnapshot> GetAsync(long userId, CancellationToken cancellationToken)
        {
            await using var transaction = await database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                cancellationToken);

            var session = await database.PlayBackSessions
                .AsNoTracking()
                .SingleOrDefaultAsync(session => session.UserId == userId, cancellationToken);

            var entries = await database.PlayBackQueueEntries
                .AsNoTracking()
                .Where(entry => entry.UserId == userId)
                .OrderBy(entry => entry.Position)
                .ToListAsync(cancellationToken);

            var selectionTrackIds = await LoadSelectionTrackIdsAsync(session, cancellationToken);
            var snapshot = await CreateSnapshotAsync(session, entries, selectionTrackIds, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return snapshot;
        }

        public async Task<ErrorOr<PlayBackSnapshot>> ExecuteAsync(
            long userId,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            if (command.CommandId == Guid.Empty || command.DeviceId == Guid.Empty || command.ExpectedVersion < 0)
            {
                return Error.Validation(description: "Command ID, device ID and a nonnegative version are required.");
            }

            if (command.Operation == null) return Error.Validation(description: "Unknown playback command.");

            var operation = command.Operation;

            var receiptId = $"{userId}:{command.CommandId}";
            var fingerprint = CreateFingerprint(command);
            var receipt = await database.PlayBackCommandReceipts
                .AsNoTracking()
                .SingleOrDefaultAsync(receipt => receipt.Id == receiptId, cancellationToken);

            if (receipt != null)
            {
                if (receipt.Fingerprint != fingerprint) return Error.Conflict(description: "Command ID was already used for a different command.");

                return await GetAsync(userId, cancellationToken);
            }

            var session = await database.PlayBackSessions
                .SingleOrDefaultAsync(session => session.UserId == userId, cancellationToken);

            if ((session?.Version ?? 0) != command.ExpectedVersion)
            {
                return Error.Conflict(description: "Queue version changed. Reload before issuing another command.");
            }

            var isProgressOnly = operation.Type == PlayBackCommandType.Checkpoint
                || operation.Type == PlayBackCommandType.Seek
                || operation.Type == PlayBackCommandType.SetPlaying;

            if (isProgressOnly)
            {
                return await ExecuteProgressCommandAsync(
                    userId,
                    session,
                    command,
                    receiptId,
                    fingerprint,
                    cancellationToken);
            }

            var queueEntries = await database.PlayBackQueueEntries
                .Where(entry => entry.UserId == userId)
                .OrderBy(entry => entry.Position)
                .ToListAsync(cancellationToken);

            var selectionTrackIds = await LoadSelectionTrackIdsAsync(session, cancellationToken);
            var state = ReadState(session, queueEntries, selectionTrackIds);
            var previousTrackId = state.Items
                .Where(entry => entry.Id == state.CurrentEntryId)
                .Select(entry => (Guid?)entry.TrackId)
                .SingleOrDefault();

            List<QueueEntry> resolvedEntries = [];

            if (operation.Type == PlayBackCommandType.Start || operation.Type == PlayBackCommandType.Insert)
            {
                var context = operation.Type == PlayBackCommandType.Start
                    ? ((StartPlayBackOperation)operation).Context
                    : ((InsertPlayBackOperation)operation).Context;

                var resolution = await resolver.ResolveAsync(userId, context, cancellationToken);

                if (resolution.IsError) return resolution.Errors;

                resolvedEntries = resolution.Value;
            }

            if (session == null && operation.Type == PlayBackCommandType.Insert) state.ActiveDeviceId = command.DeviceId;

            if (operation.Type == PlayBackCommandType.Next || operation.Type == PlayBackCommandType.Ended)
            {
                await RemoveUnavailableEntriesAsync(state, cancellationToken);
            }

            var applicationResult = PlayBackQueue.Apply(state, command, resolvedEntries, DateTime.UtcNow);

            if (applicationResult.IsError) return applicationResult.Errors;

            var trackValidation = await ValidateCurrentTrackAsync(state, cancellationToken);

            if (trackValidation.IsError) return trackValidation.Errors;

            session ??= CreateSession(userId);

            var currentTrackId = state.Items
                .Where(entry => entry.Id == state.CurrentEntryId)
                .Select(entry => (Guid?)entry.TrackId)
                .SingleOrDefault();

            var saveResult = await SaveSessionAsync(
                session,
                state,
                queueEntries,
                receiptId,
                fingerprint,
                persistQueueEntries: true,
                updateContext: operation.Type == PlayBackCommandType.Start,
                notifyTrackChanged: previousTrackId != currentTrackId,
                cancellationToken);

            if (saveResult.IsError) return saveResult.Errors;

            return await GetAsync(userId, cancellationToken);
        }

        async Task<ErrorOr<PlayBackSnapshot>> ExecuteProgressCommandAsync(
            long userId,
            PlayBackSession? session,
            PlayBackCommand command,
            string receiptId,
            string fingerprint,
            CancellationToken cancellationToken)
        {
            if (session == null)
            {
                return Error.Conflict(description: "The playback session has no current entry.");
            }

            var currentEntry = await database.PlayBackQueueEntries
                .SingleOrDefaultAsync(entry => entry.UserId == userId
                    && entry.Id == session.CurrentEntryId,
                    cancellationToken);

            List<PlayBackQueueEntry> queueEntries = [];

            if (currentEntry != null)
            {
                queueEntries.Add(currentEntry);
            }

            var state = ReadState(session, queueEntries);
            var operationResult = PlayBackQueue.Apply(state, command, [], DateTime.UtcNow);

            if (operationResult.IsError) return operationResult.Errors;

            var trackValidation = await ValidateCurrentTrackAsync(state, cancellationToken);

            if (trackValidation.IsError) return trackValidation.Errors;

            var saveResult = await SaveSessionAsync(
                session,
                state,
                queueEntries,
                receiptId,
                fingerprint,
                persistQueueEntries: false,
                updateContext: false,
                notifyTrackChanged: false,
                cancellationToken);

            if (saveResult.IsError) return saveResult.Errors;

            return await GetAsync(userId, cancellationToken);
        }

        async Task RemoveUnavailableEntriesAsync(PlayBackState state, CancellationToken cancellationToken)
        {
            var trackIds = state.Items.Select(item => item.TrackId).Distinct().ToArray();
            var availableTrackIds = await database.Tracks
                .Where(track => trackIds.Contains(track.Id)
                    && track.LifeCycleStatus == LifeCycleStatus.Active
                    && track.Audio.TranscodeStatus == ProcessingStatus.Completed)
                .Select(track => track.Id)
                .ToListAsync(cancellationToken);

            var availableTracks = availableTrackIds.ToHashSet();

            state.Items.RemoveAll(item =>
                item.Id != state.CurrentEntryId && !availableTracks.Contains(item.TrackId));
        }

        async Task<ErrorOr<Success>> ValidateCurrentTrackAsync(
            PlayBackState state,
            CancellationToken cancellationToken)
        {
            if (!state.CurrentEntryId.HasValue) return new Success();

            var currentTrackId = state.Items.Single(item => item.Id == state.CurrentEntryId).TrackId;
            var durationSeconds = await database.Tracks
                .Where(track => track.Id == currentTrackId
                    && track.LifeCycleStatus == LifeCycleStatus.Active
                    && track.Audio.TranscodeStatus == ProcessingStatus.Completed)
                .Select(track => (double?)track.DurationSeconds)
                .SingleOrDefaultAsync(cancellationToken);

            if (durationSeconds == null && state.IsPlaying)
            {
                return Error.Conflict(description: "Current track is no longer available. Select another entry.");
            }

            state.PositionSeconds = Math.Clamp(state.PositionSeconds, 0, Math.Max(0, durationSeconds ?? 0));

            return new Success();
        }

        PlayBackSession CreateSession(long userId)
        {
            var session = new PlayBackSession { UserId = userId };
            database.PlayBackSessions.Add(session);

            return session;
        }

        async Task<ErrorOr<Success>> SaveSessionAsync(
            PlayBackSession session,
            PlayBackState state,
            List<PlayBackQueueEntry> existingEntries,
            string receiptId,
            string fingerprint,
            bool persistQueueEntries,
            bool updateContext,
            bool notifyTrackChanged,
            CancellationToken cancellationToken)
        {
            session.Version++;
            session.CurrentEntryId = state.CurrentEntryId;

            if (updateContext)
            {
                await SaveContextAsync(session, state.Context, cancellationToken);
            }

            session.Shuffle = state.Shuffle;
            session.Repeat = ToDomainRepeatMode(state.Repeat);
            session.ActiveDeviceId = state.ActiveDeviceId;
            session.UpdatedAt = state.UpdatedAt;
            session.PositionSeconds = state.PositionSeconds;
            session.IsPlaying = state.IsPlaying;

            if (persistQueueEntries)
            {
                SynchronizeQueueEntries(session.UserId, existingEntries, state.Items);
            }

            database.PlayBackCommandReceipts.Add(new PlayBackCommandReceipt
            {
                Id = receiptId,
                Fingerprint = fingerprint,
                CreatedAt = DateTime.UtcNow
            });

            if (notifyTrackChanged)
            {
                await eventBus.PublishAsync(
                    new PlayBackTrackChangedEvent(session.UserId, session.Version),
                    cancellationToken);
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Error.Conflict(description: "Queue changed concurrently. Reload the queue.");
            }
            catch (DbUpdateException exception) when ((exception.InnerException as DbException)?.SqlState == "23505")
            {
                // Racing first inserts and duplicate receipts are unique-key conflicts.
                return Error.Conflict(description: "Queue changed concurrently. Reload the queue.");
            }

            return new Success();
        }

        async Task<PlayBackSnapshot> CreateSnapshotAsync(
            PlayBackSession? session,
            IReadOnlyList<PlayBackQueueEntry> entries,
            IReadOnlyList<Guid> selectionTrackIds,
            CancellationToken cancellationToken)
        {
            var state = ReadState(session, entries, selectionTrackIds);
            var trackIds = state.Items.Select(item => item.TrackId).Distinct().ToArray();

            var tracks = await database.Tracks
                .AsNoTracking()
                .Where(track => trackIds.Contains(track.Id))
                .Select(track => new QueueTrack(
                    track.Id,
                    track.Title,
                    track.Owner.Name,
                    track.OwnerUserId.ToString(),
                    track.DurationSeconds))
                .ToListAsync(cancellationToken);

            return new PlayBackSnapshot(session?.Version ?? 0, state, tracks);
        }

        static PlayBackState ReadState(
            PlayBackSession? session,
            IReadOnlyList<PlayBackQueueEntry> entries,
            IReadOnlyList<Guid>? selectionTrackIds = null)
        {
            if (session == null) return new PlayBackState();

            if (!Enum.IsDefined(session.Repeat))
            {
                throw new InvalidOperationException("Stored playback repeat mode is invalid.");
            }

            var context = ReadContext(session, selectionTrackIds ?? []);

            return new PlayBackState
            {
                Items = entries
                    .OrderBy(entry => entry.Position)
                    .Select(ToQueueEntry)
                    .ToList(),
                CurrentEntryId = session.CurrentEntryId,
                Context = context,
                Shuffle = session.Shuffle,
                Repeat = ToApplicationRepeatMode(session.Repeat),
                ActiveDeviceId = session.ActiveDeviceId,
                UpdatedAt = session.UpdatedAt,
                PositionSeconds = session.PositionSeconds,
                IsPlaying = session.IsPlaying
            };
        }

        async Task<IReadOnlyList<Guid>> LoadSelectionTrackIdsAsync(
            PlayBackSession? session,
            CancellationToken cancellationToken)
        {
            if (session?.ContextType != PlayBackContextKind.Selection)
            {
                return [];
            }

            return await database.PlayBackContextSelectionTracks
                .AsNoTracking()
                .Where(entry => entry.UserId == session.UserId)
                .OrderBy(entry => entry.Position)
                .Select(entry => entry.TrackId)
                .ToListAsync(cancellationToken);
        }

        async Task SaveContextAsync(
            PlayBackSession session,
            PlayBackContext? context,
            CancellationToken cancellationToken)
        {
            session.ContextType = null;
            session.ContextId = null;
            session.ContextLibrarySort = null;

            var existingSelectionTracks = await database.PlayBackContextSelectionTracks
                .Where(entry => entry.UserId == session.UserId)
                .OrderBy(entry => entry.Position)
                .ToListAsync(cancellationToken);

            if (context == null)
            {
                database.PlayBackContextSelectionTracks.RemoveRange(existingSelectionTracks);
                return;
            }

            session.ContextType = ToDomainContextKind(context.Type);

            switch (context.Type)
            {
                case PlayBackContextType.Playlist:
                    session.ContextId = ((PlaylistPlayBackContext)context).Id;
                    break;
                case PlayBackContextType.Album:
                    session.ContextId = ((AlbumPlayBackContext)context).Id;
                    break;
                case PlayBackContextType.Mix:
                    session.ContextId = ((MixPlayBackContext)context).Id;
                    break;
                case PlayBackContextType.Track:
                    session.ContextId = ((TrackPlayBackContext)context).Id;
                    break;
                case PlayBackContextType.Library:
                    session.ContextLibrarySort = ToDomainLibrarySort(((LibraryPlayBackContext)context).Sort);
                    break;
                case PlayBackContextType.Selection:
                {
                    var selectionTrackIds = ((SelectionPlayBackContext)context).TrackIds;
                    for (var position = 0; position < selectionTrackIds.Count; position++)
                    {
                        if (position < existingSelectionTracks.Count)
                        {
                            existingSelectionTracks[position].TrackId = selectionTrackIds[position];
                        }
                        else
                        {
                            database.PlayBackContextSelectionTracks.Add(new PlayBackContextSelectionTrack
                            {
                                UserId = session.UserId,
                                Position = position,
                                TrackId = selectionTrackIds[position]
                            });
                        }
                    }

                    if (existingSelectionTracks.Count > selectionTrackIds.Count)
                    {
                        database.PlayBackContextSelectionTracks.RemoveRange(
                            existingSelectionTracks.Skip(selectionTrackIds.Count));
                    }
                    break;
                }
                case PlayBackContextType.Favorites:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(context));
            }

            if (context.Type != PlayBackContextType.Selection)
            {
                database.PlayBackContextSelectionTracks.RemoveRange(existingSelectionTracks);
            }
        }

        static PlayBackContext? ReadContext(
            PlayBackSession session,
            IReadOnlyList<Guid> selectionTrackIds)
        {
            if (session.ContextType == null) return null;

            if (!Enum.IsDefined(session.ContextType.Value))
            {
                throw new InvalidOperationException("Stored playback context type is invalid.");
            }

            if (session.ContextLibrarySort.HasValue
                && !Enum.IsDefined(session.ContextLibrarySort.Value))
            {
                throw new InvalidOperationException("Stored playback library sort is invalid.");
            }

            return session.ContextType.Value switch
            {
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
                    session.ContextLibrarySort.HasValue
                        ? ToApplicationLibrarySort(session.ContextLibrarySort.Value)
                        : LibrarySort.Title),
                PlayBackContextKind.Selection => new SelectionPlayBackContext(selectionTrackIds),
                _ => throw new InvalidOperationException("Stored playback context fields are incomplete.")
            };
        }

        static PlayBackContextKind ToDomainContextKind(PlayBackContextType contextType)
        {
            return contextType switch
            {
                PlayBackContextType.Playlist => PlayBackContextKind.Playlist,
                PlayBackContextType.Album => PlayBackContextKind.Album,
                PlayBackContextType.Mix => PlayBackContextKind.Mix,
                PlayBackContextType.Favorites => PlayBackContextKind.Favorites,
                PlayBackContextType.Library => PlayBackContextKind.Library,
                PlayBackContextType.Track => PlayBackContextKind.Track,
                PlayBackContextType.Selection => PlayBackContextKind.Selection,
                _ => throw new ArgumentOutOfRangeException(nameof(contextType))
            };
        }

        static PlayBackLibrarySort ToDomainLibrarySort(LibrarySort librarySort)
        {
            return librarySort switch
            {
                LibrarySort.Title => PlayBackLibrarySort.Title,
                LibrarySort.Newest => PlayBackLibrarySort.Newest,
                _ => throw new ArgumentOutOfRangeException(nameof(librarySort))
            };
        }

        static LibrarySort ToApplicationLibrarySort(PlayBackLibrarySort librarySort)
        {
            return librarySort switch
            {
                PlayBackLibrarySort.Title => LibrarySort.Title,
                PlayBackLibrarySort.Newest => LibrarySort.Newest,
                _ => throw new ArgumentOutOfRangeException(nameof(librarySort))
            };
        }

        void SynchronizeQueueEntries(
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
                Origin = ToDomainEntryOrigin(entry.Origin),
                IsPriority = entry.IsPriority,
                Position = position
            };
        }

        static void UpdateQueueEntry(PlayBackQueueEntry target, QueueEntry source, int position)
        {
            target.TrackId = source.TrackId;
            target.SourceItemId = source.SourceItemId;
            target.OriginalOrder = source.OriginalOrder;
            target.Origin = ToDomainEntryOrigin(source.Origin);
            target.IsPriority = source.IsPriority;
            target.Position = position;
        }

        static QueueEntry ToQueueEntry(PlayBackQueueEntry entry)
        {
            return new QueueEntry(
                entry.Id,
                entry.TrackId,
                entry.SourceItemId,
                entry.OriginalOrder,
                ToApplicationContextType(entry.Origin),
                entry.IsPriority);
        }

        static PlayBackEntryOrigin ToDomainEntryOrigin(PlayBackContextType origin)
        {
            return origin switch
            {
                PlayBackContextType.Playlist => PlayBackEntryOrigin.Playlist,
                PlayBackContextType.Album => PlayBackEntryOrigin.Album,
                PlayBackContextType.Mix => PlayBackEntryOrigin.Mix,
                PlayBackContextType.Favorites => PlayBackEntryOrigin.Favorites,
                PlayBackContextType.Library => PlayBackEntryOrigin.Library,
                PlayBackContextType.Track => PlayBackEntryOrigin.Track,
                PlayBackContextType.Selection => PlayBackEntryOrigin.Selection,
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            };
        }

        static PlayBackContextType ToApplicationContextType(PlayBackEntryOrigin origin)
        {
            return origin switch
            {
                PlayBackEntryOrigin.Playlist => PlayBackContextType.Playlist,
                PlayBackEntryOrigin.Album => PlayBackContextType.Album,
                PlayBackEntryOrigin.Mix => PlayBackContextType.Mix,
                PlayBackEntryOrigin.Favorites => PlayBackContextType.Favorites,
                PlayBackEntryOrigin.Library => PlayBackContextType.Library,
                PlayBackEntryOrigin.Track => PlayBackContextType.Track,
                PlayBackEntryOrigin.Selection => PlayBackContextType.Selection,
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            };
        }

        static PlayBackRepeatMode ToDomainRepeatMode(RepeatMode repeatMode)
        {
            return repeatMode switch
            {
                RepeatMode.Off => PlayBackRepeatMode.Off,
                RepeatMode.Track => PlayBackRepeatMode.Track,
                _ => throw new ArgumentOutOfRangeException(nameof(repeatMode))
            };
        }

        static RepeatMode ToApplicationRepeatMode(PlayBackRepeatMode repeatMode)
        {
            return repeatMode switch
            {
                PlayBackRepeatMode.Off => RepeatMode.Off,
                PlayBackRepeatMode.Track => RepeatMode.Track,
                _ => throw new ArgumentOutOfRangeException(nameof(repeatMode))
            };
        }

        static string CreateFingerprint(PlayBackCommand command)
        {
            var serializedCommand = JsonSerializer.Serialize(command, JsonOptions);
            var commandBytes = Encoding.UTF8.GetBytes(serializedCommand);

            return Convert.ToHexString(SHA256.HashData(commandBytes));
        }
    }
}
