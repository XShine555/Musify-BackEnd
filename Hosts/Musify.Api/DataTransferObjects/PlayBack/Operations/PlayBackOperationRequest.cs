using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type") ]
    [JsonDerivedType(typeof(StartPlayBackOperationRequest), nameof(PlayBackCommandType.Start)) ]
    [JsonDerivedType(typeof(TakeOverPlayBackOperationRequest), nameof(PlayBackCommandType.TakeOver)) ]
    [JsonDerivedType(typeof(InsertPlayBackOperationRequest), nameof(PlayBackCommandType.Insert)) ]
    [JsonDerivedType(typeof(NextPlayBackOperationRequest), nameof(PlayBackCommandType.Next)) ]
    [JsonDerivedType(typeof(EndedPlayBackOperationRequest), nameof(PlayBackCommandType.Ended)) ]
    [JsonDerivedType(typeof(PreviousPlayBackOperationRequest), nameof(PlayBackCommandType.Previous)) ]
    [JsonDerivedType(typeof(SelectPlayBackOperationRequest), nameof(PlayBackCommandType.Select)) ]
    [JsonDerivedType(typeof(RemovePlayBackOperationRequest), nameof(PlayBackCommandType.Remove)) ]
    [JsonDerivedType(typeof(MovePlayBackOperationRequest), nameof(PlayBackCommandType.Move)) ]
    [JsonDerivedType(typeof(MoveToEndPlayBackOperationRequest), nameof(PlayBackCommandType.MoveToEnd)) ]
    [JsonDerivedType(typeof(ClearPlayBackOperationRequest), nameof(PlayBackCommandType.Clear)) ]
    [JsonDerivedType(typeof(SettingsPlayBackOperationRequest), nameof(PlayBackCommandType.Settings)) ]
    [JsonDerivedType(typeof(CheckpointPlayBackOperationRequest), nameof(PlayBackCommandType.Checkpoint)) ]
    [JsonDerivedType(typeof(SeekPlayBackOperationRequest), nameof(PlayBackCommandType.Seek)) ]
    [JsonDerivedType(typeof(SetPlayingPlayBackOperationRequest), nameof(PlayBackCommandType.SetPlaying)) ]
    [JsonDerivedType(typeof(TransferPlayBackOperationRequest), nameof(PlayBackCommandType.Transfer)) ]
    public abstract record PlayBackOperationRequest
    {
        [JsonIgnore]
        public abstract PlayBackCommandType Type { get; }
    }
}
