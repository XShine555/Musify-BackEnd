namespace Musify.Application.Events
{
    public record PlayBackTrackChangedEvent(long UserId, long Version);
}
