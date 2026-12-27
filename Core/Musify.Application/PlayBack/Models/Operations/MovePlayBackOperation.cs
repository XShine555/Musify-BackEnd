namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record MovePlayBackOperation(Guid EntryId, Guid BeforeEntryId) : PlayBackOperation;
}
