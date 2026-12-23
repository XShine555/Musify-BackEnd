using Musify.Application.PlayBack.Models;

namespace Musify.Application.PlayBack.Responses
{
    public record PlayBackSnapShot(
        long Version,
        PlayBackState State,
        IReadOnlyList<QueueTrack> Tracks,
        string? ContextTitle);
}
