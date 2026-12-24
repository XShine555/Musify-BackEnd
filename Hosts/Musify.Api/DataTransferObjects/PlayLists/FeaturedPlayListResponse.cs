using Musify.Api.DataTransferObjects.Tracks;

namespace Musify.Api.DataTransferObjects.PlayLists
{
    public sealed record FeaturedPlayListResponse(
        PlayListResponse PlayList,
        double DurationSeconds,
        IReadOnlyList<TrackResponse> MostPlayedTracks);
}
