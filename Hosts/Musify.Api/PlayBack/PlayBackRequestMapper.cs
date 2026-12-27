using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Operations;
using Musify.Api.DataTransferObjects.PlayBack.Settings;
using Musify.Api.DataTransferObjects.PlayBack.Starts;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Models.Starts;

namespace Musify.Api.PlayBack
{
    public static class PlayBackRequestMapper
    {
        public static PlayBackCommand ToApplication(PlayBackCommandRequest value) =>
            new PlayBackCommand(value.CommandId, value.ExpectedVersion, value.DeviceId, ToApplication(value.Operation));

        public static PlayBackOperation ToApplication(PlayBackOperationRequest value) => value switch
        {
            CheckpointPlayBackOperationRequest checkpoint => new CheckpointPlayBackOperation(
                checkpoint.ExpectedEntryId, checkpoint.PositionSeconds, checkpoint.IsPlaying),
            ClearPlayBackOperationRequest => new ClearPlayBackOperation(),
            EndedPlayBackOperationRequest ended => new EndedPlayBackOperation(ended.ExpectedEntryId),
            InsertPlayBackOperationRequest insert => new InsertPlayBackOperation(
                ToApplication(insert.Context), insert.Placement),
            MovePlayBackOperationRequest move => new MovePlayBackOperation(move.EntryId, move.BeforeEntryId),
            MoveToEndPlayBackOperationRequest moveToEnd => new MoveToEndPlayBackOperation(moveToEnd.EntryId),
            NextPlayBackOperationRequest next => new NextPlayBackOperation(next.ExpectedEntryId),
            PreviousPlayBackOperationRequest => new PreviousPlayBackOperation(),
            RemovePlayBackOperationRequest remove => new RemovePlayBackOperation(remove.EntryId),
            SeekPlayBackOperationRequest seek => new SeekPlayBackOperation(seek.ExpectedEntryId, seek.PositionSeconds),
            SelectPlayBackOperationRequest select => new SelectPlayBackOperation(select.EntryId),
            SetPlayingPlayBackOperationRequest setPlaying => new SetPlayingPlayBackOperation(
                setPlaying.ExpectedEntryId, setPlaying.IsPlaying),
            SettingsPlayBackOperationRequest settings => new SettingsPlayBackOperation(
                settings.Changes.Select(ToApplication).ToArray()),
            StartPlayBackOperationRequest start => new StartPlayBackOperation(
                ToApplication(start.Context), ToApplication(start.Start), start.Shuffle),
            TakeOverPlayBackOperationRequest => new TakeOverPlayBackOperation(),
            TransferPlayBackOperationRequest transfer => new TransferPlayBackOperation(transfer.TargetDeviceId),
            _ => throw new ArgumentOutOfRangeException(nameof(value), "UnSupported PlayBack payload.")
        };

        public static PlayBackContext ToApplication(PlayBackContextDto value) => value switch
        {
            AlbumPlayBackContextDto album => new AlbumPlayBackContext(album.Id),
            FavoritesPlayBackContextDto => new FavoritesPlayBackContext(),
            LibraryPlayBackContextDto library => new LibraryPlayBackContext(library.Sort),
            MixPlayBackContextDto mix => new MixPlayBackContext(mix.Id),
            PlaylistPlayBackContextDto playList => new PlayListPlayBackContext(playList.Id),
            SelectionPlayBackContextDto selection => new SelectionPlayBackContext(selection.TrackIds),
            TrackPlayBackContextDto track => new TrackPlayBackContext(track.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(value), "UnSupported PlayBack payload.")
        };

        public static PlayBackStart ToApplication(PlayBackStartRequest value) => value switch
        {
            BeginningPlayBackStartRequest => new BeginningPlayBackStart(),
            SourceItemPlayBackStartRequest sourceItem => new SourceItemPlayBackStart(sourceItem.SourceItemId),
            TrackPlayBackStartRequest track => new TrackPlayBackStart(track.TrackId),
            _ => throw new ArgumentOutOfRangeException(nameof(value), "UnSupported PlayBack payload.")
        };

        public static PlayBackSetting ToApplication(PlayBackSettingRequest value) => value switch
        {
            RepeatPlayBackSettingRequest repeat => new RepeatPlayBackSetting(repeat.Repeat),
            ShufflePlayBackSettingRequest shuffle => new ShufflePlayBackSetting(shuffle.Shuffle),
            AutoplayPlayBackSettingRequest autoplay => new AutoplayPlayBackSetting(autoplay.Autoplay),
            _ => throw new ArgumentOutOfRangeException(nameof(value), "UnSupported PlayBack payload.")
        };
    }
}
