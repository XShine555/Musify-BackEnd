namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record CheckpointPlayBackOperationRequest(Guid ExpectedEntryId, double PositionSeconds, bool IsPlaying) : PlayBackOperationRequest;
}
