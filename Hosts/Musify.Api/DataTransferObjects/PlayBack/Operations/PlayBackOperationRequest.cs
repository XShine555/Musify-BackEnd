using System.Text.Json.Serialization;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
    [JsonDerivedType(typeof(StartPlayBackOperationRequest), "Start")]
    [JsonDerivedType(typeof(TakeOverPlayBackOperationRequest), "TakeOver")]
    [JsonDerivedType(typeof(InsertPlayBackOperationRequest), "Insert")]
    [JsonDerivedType(typeof(NextPlayBackOperationRequest), "Next")]
    [JsonDerivedType(typeof(EndedPlayBackOperationRequest), "Ended")]
    [JsonDerivedType(typeof(PreviousPlayBackOperationRequest), "Previous")]
    [JsonDerivedType(typeof(SelectPlayBackOperationRequest), "Select")]
    [JsonDerivedType(typeof(RemovePlayBackOperationRequest), "Remove")]
    [JsonDerivedType(typeof(MovePlayBackOperationRequest), "Move")]
    [JsonDerivedType(typeof(MoveToEndPlayBackOperationRequest), "MoveToEnd")]
    [JsonDerivedType(typeof(ClearPlayBackOperationRequest), "Clear")]
    [JsonDerivedType(typeof(SettingsPlayBackOperationRequest), "Settings")]
    [JsonDerivedType(typeof(CheckpointPlayBackOperationRequest), "Checkpoint")]
    [JsonDerivedType(typeof(SeekPlayBackOperationRequest), "Seek")]
    [JsonDerivedType(typeof(SetPlayingPlayBackOperationRequest), "SetPlaying")]
    [JsonDerivedType(typeof(TransferPlayBackOperationRequest), "Transfer")]
    public abstract record PlayBackOperationRequest;
}
