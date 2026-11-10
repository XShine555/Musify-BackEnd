namespace Musify.Api.DataTransferObjects.PlayBack
{
    public sealed record QueueTrackResponse(
        Guid Id,
        string Title,
        string Artist,
        string ArtistUserId,
        double DurationSeconds);
}
