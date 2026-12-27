using Musify.Application.Albums.Responses;
using Musify.Domain.Entities.Albums;

namespace Musify.Application.Albums.Models
{
    /// <summary>An album with the data of its owner and tracks that every album response shows.</summary>
    public sealed record AlbumRow(
        Album Album,
        string OwnerName,
        int TrackCount,
        IReadOnlyList<Guid> CoverTrackIds)
    {
        public AlbumApplicationResponse ToResponse() =>
            AlbumApplicationResponse.FromEntity(Album, OwnerName, TrackCount, CoverTrackIds);
    }
}
