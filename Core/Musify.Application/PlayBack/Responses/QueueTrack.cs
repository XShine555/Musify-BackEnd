namespace Musify.Application.PlayBack.Responses
{
    public record QueueTrack(
        Guid Id,
        string Title,
        string Artist,
        long ArtistUserId,
        double DurationSeconds);
}
