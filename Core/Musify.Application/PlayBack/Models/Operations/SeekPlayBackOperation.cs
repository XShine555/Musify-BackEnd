namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record SeekPlayBackOperation(Guid ExpectedEntryId, double PositionSeconds) : PlayBackOperation;
}
