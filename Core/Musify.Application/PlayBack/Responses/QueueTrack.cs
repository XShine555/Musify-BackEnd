namespace Musify.Application.PlayBack.Responses
{
    public record QueueTrack(
        Guid Id,
        string Title,
        string Artist,
        string ArtistUserId,
        double DurationSeconds);
}
