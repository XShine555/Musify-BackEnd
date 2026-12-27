using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks.Services
{
    public static class TrackQueryExtensions
    {
        /// <summary>Loads what <see cref="TrackApplicationResponse"/> reads from the track.</summary>
        public static IQueryable<Track> IncludeResponseDetails(this IQueryable<Track> query) =>
            query
                .Include(track => track.Owner)
                .Include(track => track.Tags)
                .IncludeAcceptedCoAuthors()
                .IncludeAlbums();

        /// <summary>The same for rows that point to a track, such as the tracks of an album or the liked ones.</summary>
        public static IQueryable<TLink> IncludeTrackResponseDetails<TLink>(
            this IQueryable<TLink> query,
            Expression<Func<TLink, Track>> track)
            where TLink : class =>
            query
                .Include(track).ThenInclude(entry => entry.Owner)
                .Include(track).ThenInclude(entry => entry.Tags)
                .Include(track).ThenInclude(entry => entry.CoAuthors.Where(coAuthor => coAuthor.Status == CoAuthorStatus.Accepted))
                .ThenInclude(coAuthor => coAuthor.User)
                .Include(track).ThenInclude(entry => entry.AlbumTracks)
                .ThenInclude(albumTrack => albumTrack.Album);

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
