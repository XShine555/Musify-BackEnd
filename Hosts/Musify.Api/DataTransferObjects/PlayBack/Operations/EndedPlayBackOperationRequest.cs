namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record EndedPlayBackOperationRequest(Guid ExpectedEntryId) : PlayBackOperationRequest;
}
