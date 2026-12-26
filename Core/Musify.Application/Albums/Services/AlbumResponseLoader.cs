using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Domain.Entities.Albums;
using Musify.Domain.ValueObjects;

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
                .Where(albumTrack => albumTrack.AlbumId == album.Id
                    && albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active);

            var trackCount = await albumTracks.CountAsync(cancellationToken);
            var coverTrackIds = await albumTracks
                .OrderBy(albumTrack => albumTrack.TrackNumber)
                .Take(AlbumApplicationResponse.CoverTrackCount)
                .Select(albumTrack => albumTrack.TrackId)
                .ToListAsync(cancellationToken);

            var ownerName = await database.Users
                .AsNoTracking()
                .Where(user => user.Id == album.OwnerUserId)
                .Select(user => user.Name)
                .SingleAsync(cancellationToken);

            return AlbumApplicationResponse.FromEntity(album, ownerName, trackCount, coverTrackIds);
        }
    }
}
