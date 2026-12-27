using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Operations;
using Musify.Api.DataTransferObjects.PlayBack.Settings;
using Musify.Api.DataTransferObjects.PlayBack.Starts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.PlayBack
{
    public union PlayBackCommandValidationResult(PlayBackCommandRequest, ValidationFailed);

    static class PlayBackCommandValidator
    {
        public static PlayBackCommandValidationResult Validate(PlayBackCommandRequest command)
        {
            if (command.CommandId == Guid.Empty || command.DeviceId == Guid.Empty || command.ExpectedVersion < 0)
            {
                return new ValidationFailed("Command ID, device ID and a nonnegative version are required.");
            }

            if (!IsValidOperation(command.Operation))
            {
                return new ValidationFailed("Invalid playback operation fields.");
            }

            return command;
        }

        static bool IsValidOperation(PlayBackOperationRequest operation)
        {
            return operation switch
            {
                StartPlayBackOperationRequest start => IsValidStart(start),
                InsertPlayBackOperationRequest insert => IsValidInsert(insert),
                NextPlayBackOperationRequest next => next.ExpectedEntryId != Guid.Empty,
                EndedPlayBackOperationRequest ended => ended.ExpectedEntryId != Guid.Empty,
                SelectPlayBackOperationRequest select => select.EntryId != Guid.Empty,
                RemovePlayBackOperationRequest remove => remove.EntryId != Guid.Empty,
                MovePlayBackOperationRequest move => IsValidMove(move),
                MoveToEndPlayBackOperationRequest moveToEnd => moveToEnd.EntryId != Guid.Empty,
                SettingsPlayBackOperationRequest settings => HasDistinctSettings(settings.Changes),
                CheckpointPlayBackOperationRequest checkpoint => IsValidCheckpoint(checkpoint),
                SeekPlayBackOperationRequest seek => IsValidSeek(seek),
                SetPlayingPlayBackOperationRequest setPlaying => setPlaying.ExpectedEntryId != Guid.Empty,
                TransferPlayBackOperationRequest transfer => transfer.TargetDeviceId != Guid.Empty,
                TakeOverPlayBackOperationRequest => true,
                PreviousPlayBackOperationRequest => true,
                ClearPlayBackOperationRequest => true,
                _ => false
            };
        }

        static bool IsValidStart(StartPlayBackOperationRequest operation)
        {
            if (!IsValidContext(operation.Context))
                return false;

            return operation.Start switch
            {
                BeginningPlayBackStartRequest => true,
                TrackPlayBackStartRequest track => track.TrackId != Guid.Empty,
                SourceItemPlayBackStartRequest sourceItem => sourceItem.SourceItemId != Guid.Empty,
                _ => false
            };
        }

        static bool IsValidInsert(InsertPlayBackOperationRequest operation)
        {
            return (operation.Placement == QueuePlacement.Next || operation.Placement == QueuePlacement.End)
                && IsValidContext(operation.Context);
        }

        static bool IsValidContext(PlayBackContextDto context)
        {
            return context switch
            {
                PlaylistPlayBackContextDto playList => playList.Id != Guid.Empty,
                AlbumPlayBackContextDto album => album.Id != Guid.Empty,
                MixPlayBackContextDto mix => mix.Id != Guid.Empty,
                TrackPlayBackContextDto track => track.Id != Guid.Empty,
                LibraryPlayBackContextDto library => IsValidLibrarySort(library.Sort),
                SelectionPlayBackContextDto selection => selection.TrackIds.All(id => id != Guid.Empty),
                FavoritesPlayBackContextDto => true,
                _ => false
            };
        }

        static bool IsValidLibrarySort(PlayBackLibrarySort sort) => sort == PlayBackLibrarySort.Title || sort == PlayBackLibrarySort.Newest;

        static bool IsValidMove(MovePlayBackOperationRequest operation)
        {
            return operation.EntryId != Guid.Empty && operation.BeforeEntryId != Guid.Empty;
        }

        static bool HasDistinctSettings(IReadOnlyList<PlayBackSettingRequest> changes)
        {
            return changes.Count > 0
                && changes.All(change => change != null)
                && changes.Select(change => change.GetType()).Distinct().Count() == changes.Count;
        }

        static bool IsValidCheckpoint(CheckpointPlayBackOperationRequest operation)
        {
            return operation.ExpectedEntryId != Guid.Empty && IsValidPosition(operation.PositionSeconds);
        }

        static bool IsValidSeek(SeekPlayBackOperationRequest operation)
        {
            return operation.ExpectedEntryId != Guid.Empty && IsValidPosition(operation.PositionSeconds);
        }

        static bool IsValidPosition(double seconds) => double.IsFinite(seconds) && seconds >= 0;
    }
}
