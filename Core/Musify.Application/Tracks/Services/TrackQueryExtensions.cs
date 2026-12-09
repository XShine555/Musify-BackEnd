using Microsoft.EntityFrameworkCore;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks.Services
{
    public static class TrackQueryExtensions
    {
        public static IQueryable<Track> IncludeAcceptedCoAuthors(this IQueryable<Track> query) =>
            query
                .Include(track => track.CoAuthors.Where(coAuthor => coAuthor.Status == CoAuthorStatus.Accepted))
                .ThenInclude(coAuthor => coAuthor.User);

        public static IQueryable<Track> IncludeAlbums(this IQueryable<Track> query) =>
            query
                .Include(track => track.AlbumTracks)
                .ThenInclude(albumTrack => albumTrack.Album);
    }
}
