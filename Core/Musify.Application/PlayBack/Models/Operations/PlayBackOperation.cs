using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Operations
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type") ]
    [JsonDerivedType(typeof(StartPlayBackOperation), nameof(PlayBackCommandType.Start)) ]
    [JsonDerivedType(typeof(TakeOverPlayBackOperation), nameof(PlayBackCommandType.TakeOver)) ]
    [JsonDerivedType(typeof(InsertPlayBackOperation), nameof(PlayBackCommandType.Insert)) ]
    [JsonDerivedType(typeof(NextPlayBackOperation), nameof(PlayBackCommandType.Next)) ]
    [JsonDerivedType(typeof(EndedPlayBackOperation), nameof(PlayBackCommandType.Ended)) ]
    [JsonDerivedType(typeof(PreviousPlayBackOperation), nameof(PlayBackCommandType.Previous)) ]
    [JsonDerivedType(typeof(SelectPlayBackOperation), nameof(PlayBackCommandType.Select)) ]
    [JsonDerivedType(typeof(RemovePlayBackOperation), nameof(PlayBackCommandType.Remove)) ]
    [JsonDerivedType(typeof(MovePlayBackOperation), nameof(PlayBackCommandType.Move)) ]
    [JsonDerivedType(typeof(MoveToEndPlayBackOperation), nameof(PlayBackCommandType.MoveToEnd)) ]
    [JsonDerivedType(typeof(ClearPlayBackOperation), nameof(PlayBackCommandType.Clear)) ]
    [JsonDerivedType(typeof(SettingsPlayBackOperation), nameof(PlayBackCommandType.Settings)) ]
    [JsonDerivedType(typeof(CheckpointPlayBackOperation), nameof(PlayBackCommandType.Checkpoint)) ]
    [JsonDerivedType(typeof(SeekPlayBackOperation), nameof(PlayBackCommandType.Seek)) ]
    [JsonDerivedType(typeof(SetPlayingPlayBackOperation), nameof(PlayBackCommandType.SetPlaying)) ]
    public abstract record PlayBackOperation
    {
        [JsonIgnore]
        public abstract PlayBackCommandType Type { get; }
    }
}
