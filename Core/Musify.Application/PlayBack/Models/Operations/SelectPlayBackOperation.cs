namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record SelectPlayBackOperation(Guid EntryId) : PlayBackOperation;
}
