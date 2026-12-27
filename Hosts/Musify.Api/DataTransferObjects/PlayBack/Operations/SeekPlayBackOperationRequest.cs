namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record SeekPlayBackOperationRequest(Guid ExpectedEntryId, double PositionSeconds) : PlayBackOperationRequest;
}
