using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Operations;
using Musify.Api.DataTransferObjects.PlayBack.Settings;
using Musify.Api.DataTransferObjects.PlayBack.Starts;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.PlayBack
{
    public static class PlayBackRequestMapper
    {
        public static PlayBackCommand ToApplication(PlayBackCommandRequest value) =>
            new PlayBackCommand(value.CommandId, value.ExpectedVersion, value.DeviceId, ToApplication(value.Operation));

        public static PlayBackOperation ToApplication(PlayBackOperationRequest value) => value.Type switch
        {
            PlayBackCommandType.Checkpoint => new CheckpointPlayBackOperation(
                ((CheckpointPlayBackOperationRequest)value).ExpectedEntryId,
                ((CheckpointPlayBackOperationRequest)value).PositionSeconds,
                ((CheckpointPlayBackOperationRequest)value).IsPlaying),
            PlayBackCommandType.Clear => new ClearPlayBackOperation(),
            PlayBackCommandType.Ended => new EndedPlayBackOperation(((EndedPlayBackOperationRequest)value).ExpectedEntryId),
            PlayBackCommandType.Insert => new InsertPlayBackOperation(
                ToApplication(((InsertPlayBackOperationRequest)value).Context),
                ((InsertPlayBackOperationRequest)value).Placement),
            PlayBackCommandType.Move => new MovePlayBackOperation(
                ((MovePlayBackOperationRequest)value).EntryId,
                ((MovePlayBackOperationRequest)value).BeforeEntryId),
            PlayBackCommandType.MoveToEnd => new MoveToEndPlayBackOperation(
                ((MoveToEndPlayBackOperationRequest)value).EntryId),
            PlayBackCommandType.Next => new NextPlayBackOperation(((NextPlayBackOperationRequest)value).ExpectedEntryId),
            PlayBackCommandType.Previous => new PreviousPlayBackOperation(),
            PlayBackCommandType.Remove => new RemovePlayBackOperation(((RemovePlayBackOperationRequest)value).EntryId),
            PlayBackCommandType.Seek => new SeekPlayBackOperation(
                ((SeekPlayBackOperationRequest)value).ExpectedEntryId,
                ((SeekPlayBackOperationRequest)value).PositionSeconds),
            PlayBackCommandType.Select => new SelectPlayBackOperation(((SelectPlayBackOperationRequest)value).EntryId),
            PlayBackCommandType.SetPlaying => new SetPlayingPlayBackOperation(
                ((SetPlayingPlayBackOperationRequest)value).ExpectedEntryId,
                ((SetPlayingPlayBackOperationRequest)value).IsPlaying),
            PlayBackCommandType.Settings => new SettingsPlayBackOperation(
                ((SettingsPlayBackOperationRequest)value).Changes.Select(ToApplication).ToArray()),
            PlayBackCommandType.Start => new StartPlayBackOperation(
                ToApplication(((StartPlayBackOperationRequest)value).Context),
                ToApplication(((StartPlayBackOperationRequest)value).Start),
                ((StartPlayBackOperationRequest)value).Shuffle),
            PlayBackCommandType.TakeOver => new TakeOverPlayBackOperation(),
            PlayBackCommandType.Transfer => new TransferPlayBackOperation(
                ((TransferPlayBackOperationRequest)value).TargetDeviceId),
            _ => throw new ArgumentOutOfRangeException(nameof(value), "UnSupported PlayBack payload.")
        };

        public static PlayBackContext ToApplication(PlayBackContextDto value) => value.Type switch
        {
            PlayBackContextKind.Album => new AlbumPlayBackContext(((AlbumPlayBackContextDto)value).Id),
            PlayBackContextKind.Favorites => new FavoritesPlayBackContext(),
            PlayBackContextKind.Library => new LibraryPlayBackContext(((LibraryPlayBackContextDto)value).Sort),
            PlayBackContextKind.Mix => new MixPlayBackContext(((MixPlayBackContextDto)value).Id),
            PlayBackContextKind.Playlist => new PlaylistPlayBackContext(((PlaylistPlayBackContextDto)value).Id),
            PlayBackContextKind.Selection => new SelectionPlayBackContext(((SelectionPlayBackContextDto)value).TrackIds),
            PlayBackContextKind.Track => new TrackPlayBackContext(((TrackPlayBackContextDto)value).Id),
            _ => throw new ArgumentOutOfRangeException(nameof(value), "UnSupported PlayBack payload.")
        };

        public static PlayBackStart ToApplication(PlayBackStartRequest value) => value.Type switch
        {
            PlayBackStartType.Beginning => new BeginningPlayBackStart(),
            PlayBackStartType.SourceItem => new SourceItemPlayBackStart(
                ((SourceItemPlayBackStartRequest)value).SourceItemId),
            PlayBackStartType.Track => new TrackPlayBackStart(((TrackPlayBackStartRequest)value).TrackId),
            _ => throw new ArgumentOutOfRangeException(nameof(value), "UnSupported PlayBack payload.")
        };

        public static PlayBackSetting ToApplication(PlayBackSettingRequest value) => value.Type switch
        {
            PlayBackSettingType.Repeat => new RepeatPlayBackSetting(((RepeatPlayBackSettingRequest)value).Repeat),
            PlayBackSettingType.Shuffle => new ShufflePlayBackSetting(((ShufflePlayBackSettingRequest)value).Shuffle),
            PlayBackSettingType.Autoplay => new AutoplayPlayBackSetting(((AutoplayPlayBackSettingRequest)value).Autoplay),
            _ => throw new ArgumentOutOfRangeException(nameof(value), "UnSupported PlayBack payload.")
        };
    }
}
