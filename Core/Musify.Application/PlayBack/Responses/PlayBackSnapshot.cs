using Musify.Application.PlayBack.Models;

namespace Musify.Application.PlayBack.Responses
{
    public record PlayBackSnapshot(
        long Version,
        PlayBackState State,
        IReadOnlyList<QueueTrack> Tracks,
        string? ContextTitle);
}
