namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record SelectPlayBackOperationRequest(Guid EntryId) : PlayBackOperationRequest;
}
