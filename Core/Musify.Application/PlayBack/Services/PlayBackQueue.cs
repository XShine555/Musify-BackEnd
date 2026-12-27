using System.Diagnostics;
using Musify.Application.Configuration;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    public sealed class PlayBackQueue(PlayBackConfiguration configuration)
    {
        public PlayBackOperationResult Apply(
            PlayBackState state,
            PlayBackCommand command,
            IReadOnlyList<QueueEntry> resolved,
            DateTime now,
            bool isActiveDeviceOnline)
        {
            var operation = command.Operation;

            if ((operation is CheckpointPlayBackOperation || operation is EndedPlayBackOperation)
                && state.ActiveDeviceId != command.Metadata.DeviceId)
                return new Conflict("Only the active device can report playback progress or track completion.");

            var currentIndex = state.FindEntryIndex(state.CurrentEntryId);
            var wasPlaying = state.IsPlaying;
            var previousActiveDeviceId = state.ActiveDeviceId;

            if (state.IsPlaying && state.UpdatedAt != null
                && operation is not CheckpointPlayBackOperation
                && operation is not SeekPlayBackOperation)
                state.PositionSeconds += Math.Max(0, (now - state.UpdatedAt.Value).TotalSeconds);

            PlayBackOperationResult result = operation switch
            {
                StartPlayBackOperation start => Start(state, start, command.Metadata.DeviceId, resolved, isActiveDeviceOnline),
                TakeOverPlayBackOperation => TakeOver(state, command.Metadata.DeviceId),
                TransferPlayBackOperation transfer => Transfer(state, transfer.TargetDeviceId, currentIndex),
                InsertPlayBackOperation insert => Insert(state, insert, resolved, currentIndex),
                NextPlayBackOperation next => Advance(state, next.ExpectedEntryId, currentIndex, ended: false),
                EndedPlayBackOperation ended => Advance(state, ended.ExpectedEntryId, currentIndex, ended: true),
                PreviousPlayBackOperation => Previous(state, currentIndex),
                SelectPlayBackOperation select => SelectEntry(state, select.EntryId, command.Metadata.DeviceId, isActiveDeviceOnline),
                RemovePlayBackOperation remove => RemoveEntry(state, remove.EntryId, currentIndex),
                MovePlayBackOperation move => MoveEntry(state, move, currentIndex),
                MoveToEndPlayBackOperation moveToEnd => MoveToEnd(state, moveToEnd.EntryId, currentIndex),
                ClearPlayBackOperation => ClearManual(state),
                SettingsPlayBackOperation settings => UpdateSettings(state, settings),
                CheckpointPlayBackOperation checkpoint => UpdateCheckpoint(state, checkpoint, currentIndex),
                SeekPlayBackOperation seek => Seek(state, seek, currentIndex),
                SetPlayingPlayBackOperation setPlaying => SetPlaying(state, setPlaying, currentIndex),
                _ => throw new ArgumentOutOfRangeException(nameof(command), "Unsupported PlayBack operation.")
            };

            if (result is Success)
            {
                var isTransferredToAnotherDevice = operation is TransferPlayBackOperation
                    && previousActiveDeviceId != state.ActiveDeviceId;

                if (ChangesPosition(operation) || wasPlaying != state.IsPlaying || isTransferredToAnotherDevice)
                {
                    state.PositionRevision++;
                }

                PlayBackQueueOrder.TrimHistory(state);
                state.UpdatedAt = now;
            }

            return result;
        }

        static bool ChangesPosition(PlayBackOperation operation) =>
            operation is StartPlayBackOperation || operation is SelectPlayBackOperation
            || operation is NextPlayBackOperation || operation is PreviousPlayBackOperation
            || operation is EndedPlayBackOperation || operation is SeekPlayBackOperation;

        static PlayBackOperationResult Start(
            PlayBackState state,
            StartPlayBackOperation operation,
            Guid deviceId,
            IReadOnlyList<QueueEntry> resolved,
            bool isActiveDeviceOnline)
        {
            if (resolved.Count < 1)
            {
                return new ValidationFailed("The PlayBack context has no playable tracks.");
            }

            var selection = operation.Start switch
            {
                BeginningPlayBackStart => resolved[0],
                TrackPlayBackStart track => FindStartingEntry(resolved, entry => entry.TrackId == track.TrackId),
                SourceItemPlayBackStart sourceItem => FindStartingEntry(
                    resolved, entry => entry.SourceItemId == sourceItem.SourceItemId),
                _ => throw new ArgumentOutOfRangeException(nameof(operation), "Unsupported PlayBack start selection.")
            };
            if (selection is not QueueEntry selectedEntry)
                return selection switch
                {
                    ValidationFailed error => error,
                    _ => throw new UnreachableException("The success case is handled above."),
                };

            var pendingManualEntries = PlayBackQueueOrder.GetUpcomingManualEntries(state);

            state.Items = resolved.ToList();
            state.Context = operation.Context;
            state.CurrentEntryId = selectedEntry.Id;
            state.Items.InsertRange(state.FindEntryIndex(selectedEntry.Id) + 1, pendingManualEntries);
            state.PositionSeconds = 0;
            state.IsPlaying = true;
            EnsureReachableDevice(state, deviceId, isActiveDeviceOnline);

            state.Shuffle = false;

            if (operation.Shuffle)
                SetShuffle(state, shuffleEnabled: true);

            return new Success();
        }

        // Nothing would sound on a device that is gone, so the one that asks to play takes its place.
        static void EnsureReachableDevice(PlayBackState state, Guid deviceId, bool isActiveDeviceOnline)
        {
            if (state.ActiveDeviceId == null || !isActiveDeviceOnline)
                state.ActiveDeviceId = deviceId;
        }

        static PlayBackEntryResult FindStartingEntry(
            IReadOnlyList<QueueEntry> entries,
            Func<QueueEntry, bool> matches)
        {
            foreach (var entry in entries)
            {
                if (matches(entry))
                    return entry;
            }

            return new ValidationFailed("Starting item is outside the PlayBack context.");
        }

        static PlayBackOperationResult TakeOver(PlayBackState state, Guid deviceId)
        {
            state.ActiveDeviceId = deviceId;
            state.IsPlaying = false;
            return new Success();
        }

        static PlayBackOperationResult Transfer(PlayBackState state, Guid targetDeviceId, int currentIndex)
        {
            if (currentIndex < 0)
                return new Conflict("The PlayBack session has no current entry.");

            state.ActiveDeviceId = targetDeviceId;

            return new Success();
        }

        PlayBackOperationResult Insert(
            PlayBackState state,
            InsertPlayBackOperation operation,
            IReadOnlyList<QueueEntry> resolved,
            int currentIndex)
        {
            if (resolved.Count == 0)
                return new ValidationFailed("Playable items are required.");

            var limitedItemCount = state.Items.Count(item => item.Section != PlayBackQueueSection.Autoplay);
            if (resolved.Count > configuration.MaximumItems - limitedItemCount)
            {
                return new ValidationFailed("Queue limit exceeded.");
            }

            var firstOriginalOrder = state.Items.Count == 0
                ? 0
                : state.Items.Max(item => item.OriginalOrder) + 1;

            var insertedEntries = resolved
                .Select((item, offset) => item with
                {
                    OriginalOrder = firstOriginalOrder + offset,
                    Section = PlayBackQueueSection.Manual
                })
                .ToList();

            if (state.Items.Count == 0)
            {
                state.Items = insertedEntries;
            }
            else
            {
                var pendingManualCount = operation.Placement == QueuePlacement.Next
                    ? 0
                    : PlayBackQueueOrder.GetUpcomingManualEntries(state).Count;

                state.Items.InsertRange(currentIndex + 1 + pendingManualCount, insertedEntries);
            }

            if (currentIndex < 0)
            {
                state.CurrentEntryId = insertedEntries[0].Id;
                state.PositionSeconds = 0;
                state.IsPlaying = false;
            }

            return new Success();
        }

        static PlayBackOperationResult Advance(PlayBackState state, Guid expectedEntryId, int currentIndex, bool ended)
        {
            if (currentIndex < 0 || expectedEntryId != state.CurrentEntryId)
            {
                return new Conflict("The current queue entry changed.");
            }

            if (ended && state.Repeat == PlayBackRepeatMode.Track)
            {
                state.PositionSeconds = 0;
            }
            else if (currentIndex + 1 < state.Items.Count)
            {
                Select(state, currentIndex + 1);
            }
            else
            {
                state.IsPlaying = false;
                state.PositionSeconds = 0;
            }

            return new Success();
        }

        static PlayBackOperationResult Previous(PlayBackState state, int currentIndex)
        {
            if (currentIndex >= 0)
                Select(state, Math.Max(0, currentIndex - 1));

            return new Success();
        }

        static PlayBackOperationResult SelectEntry(
            PlayBackState state,
            Guid entryId,
            Guid deviceId,
            bool isActiveDeviceOnline)
        {
            var targetIndex = state.FindEntryIndex(entryId);

            if (targetIndex < 0)
                return new ValidationFailed("Queue entry was not found.");

            var skipsManualEntries = targetIndex > state.FindEntryIndex(state.CurrentEntryId)
                && state.Items[targetIndex].Section != PlayBackQueueSection.Manual;

            if (skipsManualEntries)
            {
                KeepManualEntriesAfter(state, entryId);
                targetIndex = state.FindEntryIndex(entryId);
            }

            Select(state, targetIndex);
            EnsureReachableDevice(state, deviceId, isActiveDeviceOnline);

            return new Success();
        }

        static void KeepManualEntriesAfter(PlayBackState state, Guid entryId)
        {
            var pendingManualEntries = PlayBackQueueOrder.GetUpcomingManualEntries(state);

            PlayBackQueueOrder.RemoveUpcomingManualEntries(state);
            state.Items.InsertRange(state.FindEntryIndex(entryId) + 1, pendingManualEntries);
        }

        static PlayBackOperationResult RemoveEntry(PlayBackState state, Guid entryId, int currentIndex)
        {
            var entryIndex = state.FindEntryIndex(entryId);

            if (entryIndex <= currentIndex)
            {
                return new ValidationFailed("Only upcoming entries can be changed.");
            }

            state.Items.RemoveAt(entryIndex);

            return new Success();
        }

        static PlayBackOperationResult MoveEntry(PlayBackState state, MovePlayBackOperation operation, int currentIndex)
        {
            var entryIndex = state.FindEntryIndex(operation.EntryId);
            var destinationIndex = state.FindEntryIndex(operation.BeforeEntryId);

            if (entryIndex <= currentIndex || destinationIndex <= currentIndex)
            {
                return new ValidationFailed("Only upcoming entries can be moved.");
            }

            if (operation.BeforeEntryId == operation.EntryId)
                return new Success();

            PlayBackQueueOrder.MoveBefore(state, state.Items[entryIndex], operation.BeforeEntryId);

            return new Success();
        }

        static PlayBackOperationResult MoveToEnd(PlayBackState state, Guid entryId, int currentIndex)
        {
            var entryIndex = state.FindEntryIndex(entryId);

            if (entryIndex <= currentIndex)
                return new ValidationFailed("Only upcoming entries can be moved.");

            var items = state.Items;
            var entry = items[entryIndex];
            items.RemoveAt(entryIndex);
            items.Add(entry);
            PlayBackQueueOrder.GroupUpcomingBySection(state);

            return new Success();
        }

        static PlayBackOperationResult ClearManual(PlayBackState state)
        {
            PlayBackQueueOrder.RemoveUpcomingManualEntries(state);

            return new Success();
        }

        static PlayBackOperationResult UpdateSettings(PlayBackState state, SettingsPlayBackOperation operation)
        {
            foreach (var change in operation.Changes)
            {
                switch (change)
                {
                    case RepeatPlayBackSetting repeat:
                        state.Repeat = repeat.Repeat;
                        break;
                    case ShufflePlayBackSetting shuffle:
                        SetShuffle(state, shuffleEnabled: shuffle.Shuffle);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(operation), "Unsupported playback setting.");
                }
            }

            return new Success();
        }

        static PlayBackOperationResult UpdateCheckpoint(
            PlayBackState state,
            CheckpointPlayBackOperation operation,
            int currentIndex)
        {
            if (currentIndex < 0 || operation.ExpectedEntryId != state.CurrentEntryId)
            {
                return new Conflict("The current queue entry changed.");
            }

            state.PositionSeconds = operation.PositionSeconds;
            state.IsPlaying = operation.IsPlaying;

            return new Success();
        }

        static PlayBackOperationResult Seek(PlayBackState state, SeekPlayBackOperation operation, int currentIndex)
        {
            return UpdateCheckpoint(state,
                new CheckpointPlayBackOperation(operation.ExpectedEntryId, operation.PositionSeconds, IsPlaying: state.IsPlaying),
                currentIndex);
        }

        static PlayBackOperationResult SetPlaying(
            PlayBackState state,
            SetPlayingPlayBackOperation operation,
            int currentIndex)
        {
            return UpdateCheckpoint(state,
                new CheckpointPlayBackOperation(operation.ExpectedEntryId, state.PositionSeconds, IsPlaying: operation.IsPlaying),
                currentIndex);
        }

        static void Select(PlayBackState state, int index)
        {
            var currentIndex = state.FindEntryIndex(state.CurrentEntryId);
            if (currentIndex >= 0)
                state.Items[currentIndex] = state.Items[currentIndex] with { IsPlayed = true };

            state.CurrentEntryId = state.Items[index].Id;
            state.PositionSeconds = 0;
            state.IsPlaying = true;

            if (index < currentIndex)
                PlayBackQueueOrder.GroupUpcomingBySection(state);
        }

        static void SetShuffle(PlayBackState state, bool shuffleEnabled)
        {
            if (state.Shuffle == shuffleEnabled)
                return;

            state.Shuffle = shuffleEnabled;

            if (shuffleEnabled)
                PlayBackQueueOrder.ShuffleContext(state);
            else
                PlayBackQueueOrder.RestoreContextOrder(state);
        }
    }
}
