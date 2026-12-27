namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record SetPlayingPlayBackOperation(Guid ExpectedEntryId, bool IsPlaying) : PlayBackOperation;
}
