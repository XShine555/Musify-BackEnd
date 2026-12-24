using Musify.Application.Tracks.Responses;

namespace Musify.Application.PlayLists.Responses
{
    public record FeaturedPlayListApplicationResponse(
        PlayListApplicationResponse PlayList,
        double DurationSeconds,
        IReadOnlyList<TrackApplicationResponse> MostPlayedTracks);
}
