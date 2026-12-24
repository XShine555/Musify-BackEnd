namespace Musify.Application.Tracks.Responses
{
    /// <summary>A track of a list that remembers when each track was added, such as a playlist or the liked tracks.</summary>
    public record AddedTrackApplicationResponse(TrackApplicationResponse Track, DateTime AddedAt);
}
