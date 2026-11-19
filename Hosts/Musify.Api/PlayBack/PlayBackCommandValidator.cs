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
    public union PlayBackCommandValidationResult(PlayBackCommandRequest, ValidationFailed) : IAppResult<PlayBackCommandRequest>;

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
            return operation.Type switch
            {
                PlayBackCommandType.Start => IsValidStart((StartPlayBackOperationRequest)operation),
                PlayBackCommandType.Insert => IsValidInsert((InsertPlayBackOperationRequest)operation),
                PlayBackCommandType.Next => ((NextPlayBackOperationRequest)operation).ExpectedEntryId != Guid.Empty,
                PlayBackCommandType.Ended => ((EndedPlayBackOperationRequest)operation).ExpectedEntryId != Guid.Empty,
                PlayBackCommandType.Select => ((SelectPlayBackOperationRequest)operation).EntryId != Guid.Empty,
                PlayBackCommandType.Remove => ((RemovePlayBackOperationRequest)operation).EntryId != Guid.Empty,
                PlayBackCommandType.Move => IsValidMove((MovePlayBackOperationRequest)operation),
                PlayBackCommandType.MoveToEnd => ((MoveToEndPlayBackOperationRequest)operation).EntryId != Guid.Empty,
                PlayBackCommandType.Settings => HasDistinctSettings(((SettingsPlayBackOperationRequest)operation).Changes),
                PlayBackCommandType.Checkpoint => IsValidCheckpoint((CheckpointPlayBackOperationRequest)operation),
                PlayBackCommandType.Seek => IsValidSeek((SeekPlayBackOperationRequest)operation),
                PlayBackCommandType.SetPlaying => ((SetPlayingPlayBackOperationRequest)operation).ExpectedEntryId != Guid.Empty,
                PlayBackCommandType.Transfer => ((TransferPlayBackOperationRequest)operation).TargetDeviceId != Guid.Empty,
                PlayBackCommandType.TakeOver => true,
                PlayBackCommandType.Previous => true,
                PlayBackCommandType.Clear => true,
                _ => false
            };
        }

        static bool IsValidStart(StartPlayBackOperationRequest operation)
        {
            if (!IsValidContext(operation.Context))
                return false;

            return operation.Start.Type switch
            {
                PlayBackStartType.Beginning => true,
                PlayBackStartType.Track => ((TrackPlayBackStartRequest)operation.Start).TrackId != Guid.Empty,
                PlayBackStartType.SourceItem => ((SourceItemPlayBackStartRequest)operation.Start).SourceItemId != Guid.Empty,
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
            return context.Type switch
            {
                PlayBackContextKind.Playlist => ((PlaylistPlayBackContextDto)context).Id != Guid.Empty,
                PlayBackContextKind.Album => ((AlbumPlayBackContextDto)context).Id != Guid.Empty,
                PlayBackContextKind.Mix => ((MixPlayBackContextDto)context).Id != Guid.Empty,
                PlayBackContextKind.Track => ((TrackPlayBackContextDto)context).Id != Guid.Empty,
                PlayBackContextKind.Library => IsValidLibrarySort(((LibraryPlayBackContextDto)context).Sort),
                PlayBackContextKind.Selection => ((SelectionPlayBackContextDto)context).TrackIds.All(id => id != Guid.Empty),
                PlayBackContextKind.Favorites => true,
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
                && changes.Select(change => change.Type).Distinct().Count() == changes.Count;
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
