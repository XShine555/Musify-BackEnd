namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record MoveToEndPlayBackOperation(Guid EntryId) : PlayBackOperation;
}
