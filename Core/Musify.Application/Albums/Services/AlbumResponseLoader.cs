using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Domain.Entities.Albums;

namespace Musify.Application.Albums.Services
{
    public static class AlbumResponseLoader
    {
        public static async Task<AlbumApplicationResponse> LoadAsync(
            IDatabase database,
            Album album,
            CancellationToken cancellationToken)
        {
            var albumTracks = database.AlbumHasTracks
                .AsNoTracking()
                .Where(albumTrack => albumTrack.AlbumId == album.Id);

            var trackCount = await albumTracks.CountAsync(cancellationToken);
            var coverTrackIds = await albumTracks
                .OrderBy(albumTrack => albumTrack.TrackNumber)
                .Take(AlbumApplicationResponse.CoverTrackCount)
                .Select(albumTrack => albumTrack.TrackId)
                .ToListAsync(cancellationToken);

            return AlbumApplicationResponse.FromEntity(album, trackCount, coverTrackIds);
        }
    }
}
