namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record RemovePlayBackOperationRequest(Guid EntryId) : PlayBackOperationRequest;
}
