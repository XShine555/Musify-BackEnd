namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record MoveToEndPlayBackOperationRequest(Guid EntryId) : PlayBackOperationRequest;
}
