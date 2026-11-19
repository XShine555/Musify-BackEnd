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
                PlayBackCommandType.Clear => ClearUpcoming(state, currentIndex),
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

            state.Items = resolved.ToList();
            state.Context = operation.Context;
            state.CurrentEntryId = selectedEntry.Id;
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

            if (resolved.Count > configuration.MaximumItems - state.Items.Count)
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
                    IsPriority = operation.Placement == QueuePlacement.Next
                })
                .ToList();

            if (state.Items.Count == 0)
            {
                state.Items = insertedEntries;
            }
            else
            {
                var insertionIndex = operation.Placement == QueuePlacement.Next ? currentIndex + 1 : state.Items.Count;
                state.Items.InsertRange(insertionIndex, insertedEntries);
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

            Select(state, targetIndex);

            return new Success();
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

            var items = state.Items;
            var entry = items[entryIndex];
            items.RemoveAt(entryIndex);

            if (destinationIndex > entryIndex)
                destinationIndex--;

            items.Insert(destinationIndex, entry);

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

            return new Success();
        }

        static PlayBackOperationResult ClearUpcoming(PlayBackState state, int currentIndex)
        {
            var upcomingCount = state.Items.Count - currentIndex - 1;
            if (upcomingCount > 0)
                state.Items.RemoveRange(currentIndex + 1, upcomingCount);

            return new Success();
        }

        static PlayBackOperationResult UpdateSettings(PlayBackState state, SettingsPlayBackOperation operation)
        {
            foreach (var change in operation.Changes)
            {
                if (change.Type == PlayBackSettingType.Repeat)
                {
                    state.Repeat = ((RepeatPlayBackSetting)change).Repeat;
                }
                else
                {
                    SetShuffle(state, shuffleEnabled: ((ShufflePlayBackSetting)change).Shuffle);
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
            state.CurrentEntryId = state.Items[index].Id;
            state.PositionSeconds = 0;
            state.IsPlaying = true;
        }

        static void SetShuffle(PlayBackState state, bool shuffleEnabled)
        {
            if (state.Shuffle == shuffleEnabled)
                return;

            state.Shuffle = shuffleEnabled;
            var currentIndex = state.FindEntryIndex(state.CurrentEntryId);
            if (currentIndex + 1 == state.Items.Count)
                return;

            var upcomingEntries = state.Items.Skip(currentIndex + 1).ToArray();
            var priorityEntries = upcomingEntries.Where(item => item.IsPriority).ToArray();
            var remainingEntries = upcomingEntries.Where(item => !item.IsPriority).ToArray();

            if (shuffleEnabled)
            {
                Random.Shared.Shuffle(remainingEntries);
            }
            else
            {
                remainingEntries = remainingEntries.OrderBy(item => item.OriginalOrder).ToArray();
            }

            var items = state.Items;
            items.RemoveRange(currentIndex + 1, upcomingEntries.Length);
            items.AddRange(priorityEntries);
            items.AddRange(remainingEntries);
        }
    }
}
