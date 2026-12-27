namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record MovePlayBackOperationRequest(Guid EntryId, Guid BeforeEntryId) : PlayBackOperationRequest;
}
