using ErrorOr;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Models.Settings;

namespace Musify.Application.PlayBack.Services
{
    public static class PlayBackQueue
    {
        public static ErrorOr<Success> Apply(
            PlayBackState state,
            PlayBackCommand command,
            IReadOnlyList<QueueEntry> resolved,
            DateTime now)
        {
            var operation = command.Operation;

            if (operation.Type != PlayBackCommandType.Start
                && operation.Type != PlayBackCommandType.TakeOver
                && state.ActiveDeviceId != command.DeviceId)
                return Error.Conflict(description: "Another device owns playback. Take over explicitly.");

            var currentIndex = state.Items.FindIndex(item => item.Id == state.CurrentEntryId);

            ErrorOr<Success> result = operation.Type switch
            {
                PlayBackCommandType.Start => Start(state, (StartPlayBackOperation)operation, command.DeviceId, resolved),
                PlayBackCommandType.TakeOver => TakeOver(state, command.DeviceId),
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
                _ => Error.Validation(description: "Unknown playback command.")
            };

            if (!result.IsError) state.UpdatedAt = now;

            return result;
        }

        static ErrorOr<Success> Start(
            PlayBackState state,
            StartPlayBackOperation operation,
            Guid deviceId,
            IReadOnlyList<QueueEntry> resolved)
        {
            if (resolved.Count == 0) return Error.Validation(description: "The playback context has no playable tracks.");

            if (operation.Start == null) return Error.Validation(description: "A start selection is required.");

            var selection = operation.Start.Type switch
            {
                PlayBackStartType.Beginning => resolved[0],
                PlayBackStartType.Track => FindStartingEntry(resolved, entry =>
                    entry.TrackId == ((TrackPlayBackStart)operation.Start).TrackId),
                PlayBackStartType.SourceItem => FindStartingEntry(resolved, entry =>
                    entry.SourceItemId == ((SourceItemPlayBackStart)operation.Start).SourceItemId),
                _ => Error.Validation(description: "Unknown start selection.")
            };
            if (selection.IsError) return selection.Errors;

            var selectedEntry = selection.Value;

            state.Items = resolved.ToList();
            state.Context = operation.Context;
            state.CurrentEntryId = selectedEntry.Id;
            state.PositionSeconds = 0;
            state.IsPlaying = true;
            state.ActiveDeviceId = deviceId;
            state.Shuffle = false;

            if (operation.Shuffle) SetShuffle(state, enabled: true);

            return new Success();
        }

        static ErrorOr<QueueEntry> FindStartingEntry(
            IReadOnlyList<QueueEntry> entries,
            Func<QueueEntry, bool> matches)
        {
            foreach (var entry in entries)
            {
                if (matches(entry)) return entry;
            }

            return Error.Validation(description: "Starting item is outside the playback context.");
        }

        static ErrorOr<Success> TakeOver(PlayBackState state, Guid deviceId)
        {
            state.ActiveDeviceId = deviceId;
            state.IsPlaying = false;
            return new Success();
        }

        static ErrorOr<Success> Insert(
            PlayBackState state,
            InsertPlayBackOperation operation,
            IReadOnlyList<QueueEntry> resolved,
            int currentIndex)
        {
            if (resolved.Count == 0
                || (operation.Placement != QueuePlacement.Next && operation.Placement != QueuePlacement.End))
                return Error.Validation(description: "Playable items and a valid placement are required.");

            if (state.Items.Count + resolved.Count > PlayBackContextResolver.MaximumItems)
                return Error.Validation(description: "Queue limit exceeded.");

            var firstOriginalOrder = state.Items.Count == 0
                ? 0
                : state.Items.Max(item => item.OriginalOrder) + 1;

            var insertedEntries = resolved
                .Select((item, offset) => item with
                {
                    OriginalOrder = firstOriginalOrder + offset,
                    IsPriority = operation.Placement == QueuePlacement.Next
                } )
                .ToList();

            var insertionIndex = operation.Placement == QueuePlacement.Next ? currentIndex + 1 : state.Items.Count;
            state.Items.InsertRange(insertionIndex, insertedEntries);

            if (currentIndex < 0)
            {
                state.CurrentEntryId = insertedEntries[0].Id;
                state.PositionSeconds = 0;
                state.IsPlaying = false;
            }

            return new Success();
        }

        static ErrorOr<Success> Advance(PlayBackState state, Guid expectedEntryId, int currentIndex, bool ended)
        {
            if (currentIndex < 0 || expectedEntryId != state.CurrentEntryId) return Error.Conflict(description: "The current queue entry changed.");

            if (ended && state.Repeat == RepeatMode.Track)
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

        static ErrorOr<Success> Previous(PlayBackState state, int currentIndex)
        {
            if (currentIndex >= 0) Select(state, Math.Max(0, currentIndex - 1));

            return new Success();
        }

        static ErrorOr<Success> SelectEntry(PlayBackState state, Guid entryId)
        {
            var targetIndex = state.Items.FindIndex(item => item.Id == entryId);

            if (targetIndex < 0) return Error.Validation(description: "Queue entry was not found.");

            Select(state, targetIndex);

            return new Success();
        }

        static ErrorOr<Success> RemoveEntry(PlayBackState state, Guid entryId, int currentIndex)
        {
            var entryIndex = state.Items.FindIndex(item => item.Id == entryId);

            if (entryIndex <= currentIndex) return Error.Validation(description: "Only upcoming entries can be changed.");

            state.Items.RemoveAt(entryIndex);

            return new Success();
        }

        static ErrorOr<Success> MoveEntry(PlayBackState state, MovePlayBackOperation operation, int currentIndex)
        {
            var entryIndex = state.Items.FindIndex(item => item.Id == operation.EntryId);
            var destinationIndex = state.Items.FindIndex(item => item.Id == operation.BeforeEntryId);

            if (entryIndex <= currentIndex || destinationIndex <= currentIndex)
            {
                return Error.Validation(description: "Only upcoming entries can be moved.");
            }

            if (operation.BeforeEntryId == operation.EntryId) return new Success();

            var entry = state.Items[entryIndex];
            state.Items.RemoveAt(entryIndex);

            if (destinationIndex > entryIndex) destinationIndex--;

            state.Items.Insert(destinationIndex, entry);

            return new Success();
        }

        static ErrorOr<Success> MoveToEnd(PlayBackState state, Guid entryId, int currentIndex)
        {
            var entryIndex = state.Items.FindIndex(item => item.Id == entryId);

            if (entryIndex <= currentIndex) return Error.Validation(description: "Only upcoming entries can be moved.");

            var entry = state.Items[entryIndex];
            state.Items.RemoveAt(entryIndex);
            state.Items.Add(entry);

            return new Success();
        }

        static ErrorOr<Success> ClearUpcoming(PlayBackState state, int currentIndex)
        {
            state.Items.RemoveRange(currentIndex + 1, state.Items.Count - currentIndex - 1);

            return new Success();
        }

        static ErrorOr<Success> UpdateSettings(PlayBackState state, SettingsPlayBackOperation operation)
        {
            if (operation.Changes.Count == 0
                || operation.Changes.Any(change => change == null)
                || operation.Changes.Select(change => change.Type).Distinct().Count() != operation.Changes.Count)
            {
                return Error.Validation(description: "Distinct setting changes are required.");
            }

            foreach (var change in operation.Changes)
            {
                if (!Enum.IsDefined(change.Type)
                    || (change.Type == PlayBackSettingType.Repeat
                        && !Enum.IsDefined(((RepeatPlayBackSetting)change).Repeat)))
                {
                    return Error.Validation(description: "Unknown setting value.");
                }
            }

            foreach (var change in operation.Changes)
            {
                if (change.Type == PlayBackSettingType.Repeat)
                {
                    state.Repeat = ((RepeatPlayBackSetting)change).Repeat;
                }
                else
                {
                    SetShuffle(state, enabled: ((ShufflePlayBackSetting)change).Shuffle);
                }
            }

            return new Success();
        }

        static ErrorOr<Success> UpdateCheckpoint(
            PlayBackState state,
            CheckpointPlayBackOperation operation,
            int currentIndex)
        {
            if (currentIndex < 0 || operation.ExpectedEntryId != state.CurrentEntryId)
            {
                return Error.Conflict(description: "The current queue entry changed.");
            }

            if (!double.IsFinite(operation.PositionSeconds) || operation.PositionSeconds < 0)
            {
                return Error.Validation(description: "Invalid playback position.");
            }

            state.PositionSeconds = operation.PositionSeconds;
            state.IsPlaying = operation.IsPlaying;

            return new Success();
        }

        static ErrorOr<Success> Seek(PlayBackState state, SeekPlayBackOperation operation, int currentIndex)
        {
            return UpdateCheckpoint(state,
                new CheckpointPlayBackOperation(operation.ExpectedEntryId, operation.PositionSeconds, IsPlaying: state.IsPlaying),
                currentIndex);
        }

        static ErrorOr<Success> SetPlaying(PlayBackState state, SetPlayingPlayBackOperation operation, int currentIndex)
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

        static void SetShuffle(PlayBackState state, bool enabled)
        {
            if (state.Shuffle == enabled) return;

            var currentIndex = state.Items.FindIndex(item => item.Id == state.CurrentEntryId);
            var upcomingEntries = state.Items.Skip(currentIndex + 1).ToArray();
            var priorityEntries = upcomingEntries.Where(item => item.IsPriority).ToArray();
            var remainingEntries = upcomingEntries.Where(item => !item.IsPriority).ToArray();

            if (enabled)
            {
                Random.Shared.Shuffle(remainingEntries);
            }
            else
            {
                remainingEntries = remainingEntries.OrderBy(item => item.OriginalOrder).ToArray();
            }

            state.Items.RemoveRange(currentIndex + 1, upcomingEntries.Length);
            state.Items.AddRange(priorityEntries);
            state.Items.AddRange(remainingEntries);
            state.Shuffle = enabled;
        }
    }
}
