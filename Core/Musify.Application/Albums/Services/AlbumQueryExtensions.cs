using Musify.Application.Albums.Models;
using Musify.Application.Albums.Responses;
using Musify.Domain.Entities.Albums;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums.Services
{
    public static class AlbumQueryExtensions
    {
        public static IQueryable<AlbumRow> SelectRow(this IQueryable<Album> query) =>
            query.Select(album => new AlbumRow(
                album,
                album.Owner.Name,
                album.AlbumTracks.Count(albumTrack => albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active),
                album.AlbumTracks
                    .Where(albumTrack => albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active)
                    .OrderBy(albumTrack => albumTrack.TrackNumber)
                    .Take(AlbumApplicationResponse.CoverTrackCount)
                    .Select(albumTrack => albumTrack.TrackId)
                    .ToList()));
    }
}
