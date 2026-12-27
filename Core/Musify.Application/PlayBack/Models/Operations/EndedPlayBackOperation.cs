namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record EndedPlayBackOperation(Guid ExpectedEntryId) : PlayBackOperation;
}
