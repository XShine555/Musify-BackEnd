namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record NextPlayBackOperationRequest(Guid ExpectedEntryId) : PlayBackOperationRequest;
}
