namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record SetPlayingPlayBackOperationRequest(Guid ExpectedEntryId, bool IsPlaying) : PlayBackOperationRequest;
}
