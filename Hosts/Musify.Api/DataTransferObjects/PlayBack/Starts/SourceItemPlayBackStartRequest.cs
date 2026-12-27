namespace Musify.Api.DataTransferObjects.PlayBack.Starts
{
    public sealed record SourceItemPlayBackStartRequest(Guid SourceItemId) : PlayBackStartRequest;
}
