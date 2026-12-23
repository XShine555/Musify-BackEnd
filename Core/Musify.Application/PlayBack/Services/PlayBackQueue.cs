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
            bool isActiveDeviceOnline = false)
        {
            var operation = command.Operation;

            if ((operation.Type == PlayBackCommandType.Checkpoint || operation.Type == PlayBackCommandType.Ended)
                && state.ActiveDeviceId != command.Metadata.DeviceId)
                return new Conflict("Only the active device can report playback progress or track completion.");

            var currentIndex = state.FindEntryIndex(state.CurrentEntryId);
            var wasPlaying = state.IsPlaying;
            var previousActiveDeviceId = state.ActiveDeviceId;

            if (state.IsPlaying && state.UpdatedAt != null
                && operation.Type != PlayBackCommandType.Checkpoint
                && operation.Type != PlayBackCommandType.Seek)
                state.PositionSeconds += Math.Max(0, (now - state.UpdatedAt.Value).TotalSeconds);

            PlayBackOperationResult result = operation.Type switch
            {
                PlayBackCommandType.Start => Start(state, (StartPlayBackOperation)operation, command.Metadata.DeviceId, resolved, isActiveDeviceOnline),
                PlayBackCommandType.TakeOver => TakeOver(state, command.Metadata.DeviceId),
                PlayBackCommandType.Transfer => Transfer(state, ((TransferPlayBackOperation)operation).TargetDeviceId, currentIndex),
                PlayBackCommandType.Insert => Insert(state, (InsertPlayBackOperation)operation, resolved, currentIndex),
                PlayBackCommandType.Next => Advance(state, ((NextPlayBackOperation)operation).ExpectedEntryId, currentIndex, ended: false),
                PlayBackCommandType.Ended => Advance(state, ((EndedPlayBackOperation)operation).ExpectedEntryId, currentIndex, ended: true),
                PlayBackCommandType.Previous => Previous(state, currentIndex),
                PlayBackCommandType.Select => SelectEntry(state, ((SelectPlayBackOperation)operation).EntryId),
                PlayBackCommandType.Remove => RemoveEntry(state, ((RemovePlayBackOperation)operation).EntryId, currentIndex),
                PlayBackCommandType.Move => MoveEntry(state, (MovePlayBackOperation)operation, currentIndex),
                PlayBackCommandType.MoveToEnd => MoveToEnd(state, ((MoveToEndPlayBackOperation)operation).EntryId, currentIndex),
                PlayBackCommandType.Clear => ClearManual(state),
                PlayBackCommandType.Settings => UpdateSettings(state, (SettingsPlayBackOperation)operation),
                PlayBackCommandType.Checkpoint => UpdateCheckpoint(state, (CheckpointPlayBackOperation)operation, currentIndex),
                PlayBackCommandType.Seek => Seek(state, (SeekPlayBackOperation)operation, currentIndex),
                PlayBackCommandType.SetPlaying => SetPlaying(state, (SetPlayingPlayBackOperation)operation, currentIndex),
                _ => throw new ArgumentOutOfRangeException(nameof(command), "UnSupported PlayBack operation.")
            };

            if (result is Success)
            {
                var isTransferredToAnotherDevice = operation.Type == PlayBackCommandType.Transfer
                    && previousActiveDeviceId != state.ActiveDeviceId;

                if (ChangesPosition(operation.Type) || wasPlaying != state.IsPlaying || isTransferredToAnotherDevice)
                {
                    state.PositionRevision++;
                }

                PlayBackQueueOrder.TrimHistory(state);
                state.UpdatedAt = now;
            }

            return result;
        }

        static bool ChangesPosition(PlayBackCommandType type) =>
            type == PlayBackCommandType.Start || type == PlayBackCommandType.Select
            || type == PlayBackCommandType.Next || type == PlayBackCommandType.Previous
            || type == PlayBackCommandType.Ended || type == PlayBackCommandType.Seek;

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

            var selection = operation.Start.Type switch
            {
                PlayBackStartType.Beginning => resolved[0],
                PlayBackStartType.Track => FindStartingEntry(resolved, entry =>
                    entry.TrackId == ((TrackPlayBackStart)operation.Start).TrackId),
                PlayBackStartType.SourceItem => FindStartingEntry(resolved, entry =>
                    entry.SourceItemId == ((SourceItemPlayBackStart)operation.Start).SourceItemId),
                _ => throw new ArgumentOutOfRangeException(nameof(operation), "UnSupported PlayBack start selection.")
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
            if (state.ActiveDeviceId == null || !isActiveDeviceOnline)
                state.ActiveDeviceId = deviceId;

            state.Shuffle = false;

            if (operation.Shuffle)
                SetShuffle(state, shuffleEnabled: true);

            return new Success();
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

        static PlayBackOperationResult SelectEntry(PlayBackState state, Guid entryId)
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

            return new Success();
        }

        static void KeepManualEntriesAfter(PlayBackState state, Guid entryId)
        {
            var pendingManualEntries = PlayBackQueueOrder.GetUpcomingManualEntries(state);

            PlayBackQueueOrder.RemoveUpcoming(state, PlayBackQueueSection.Manual);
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
            PlayBackQueueOrder.RemoveUpcoming(state, PlayBackQueueSection.Manual);

            return new Success();
        }

        static PlayBackOperationResult UpdateSettings(PlayBackState state, SettingsPlayBackOperation operation)
        {
            foreach (var change in operation.Changes)
            {
                switch (change.Type)
                {
                    case PlayBackSettingType.Repeat:
                        state.Repeat = ((RepeatPlayBackSetting)change).Repeat;
                        break;
                    case PlayBackSettingType.Shuffle:
                        SetShuffle(state, shuffleEnabled: ((ShufflePlayBackSetting)change).Shuffle);
                        break;
                    case PlayBackSettingType.Autoplay:
                        SetAutoplay(state, autoplayEnabled: ((AutoplayPlayBackSetting)change).Autoplay);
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

        static void SetAutoplay(PlayBackState state, bool autoplayEnabled)
        {
            state.IsAutoplayEnabled = autoplayEnabled;

            if (!autoplayEnabled)
                PlayBackQueueOrder.RemoveUpcoming(state, PlayBackQueueSection.Autoplay);
        }
    }
}
