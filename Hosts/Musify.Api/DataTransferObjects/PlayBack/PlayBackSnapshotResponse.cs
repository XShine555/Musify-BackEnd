namespace Musify.Api.DataTransferObjects.PlayBack
{
    public sealed record PlayBackSnapshotResponse(
        long Version,
        PlayBackStateResponse State,
        IReadOnlyList<QueueTrackResponse> Tracks,
        string? ContextTitle);
}
