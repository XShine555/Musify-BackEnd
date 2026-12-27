namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record NextPlayBackOperation(Guid ExpectedEntryId) : PlayBackOperation;
}
