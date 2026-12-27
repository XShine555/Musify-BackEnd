namespace Musify.Api.DataTransferObjects.PlayBack.Starts
{
    public sealed record TrackPlayBackStartRequest(Guid TrackId) : PlayBackStartRequest;
}
