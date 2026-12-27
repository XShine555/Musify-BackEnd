namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record RemovePlayBackOperation(Guid EntryId) : PlayBackOperation;
}
