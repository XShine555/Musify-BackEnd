using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks.Services
{
    public static class TrackResponseLoader
    {
        public static async Task<TrackApplicationResponse?> FindActiveAsync(
            IDatabase database,
            Guid trackId,
            long? requestingUserId,
            CancellationToken cancellationToken)
        {
            var entry = await database.Tracks
                .AsNoTracking()
                .IncludeResponseDetails()
                .Where(track => track.Id == trackId && track.LifeCycleStatus == LifeCycleStatus.Active)
                .Select(track => new { Track = track, ListensCount = track.ListeningHistories.Count(l => l.IsCounted) })
                .SingleOrDefaultAsync(cancellationToken);

            if (entry == null)
                return null;

            return TrackApplicationResponse.FromEntity(entry.Track, entry.ListensCount, requestingUserId);
        }

        public static async Task<TrackApplicationResponse> LoadAsync(
            IDatabase database,
            Track track,
            long requestingUserId,
            CancellationToken cancellationToken)
        {
            await database.TrackCoAuthors
                .Where(coAuthor => coAuthor.TrackId == track.Id && coAuthor.Status == CoAuthorStatus.Accepted)
                .Include(coAuthor => coAuthor.User)
                .LoadAsync(cancellationToken);

            await database.AlbumHasTracks
                .Where(albumTrack => albumTrack.TrackId == track.Id)
                .Include(albumTrack => albumTrack.Album)
                .LoadAsync(cancellationToken);

            var listensCount = await database.ListeningHistories
                .CountAsync(listen => listen.TrackId == track.Id && listen.IsCounted, cancellationToken);

            return TrackApplicationResponse.FromEntity(track, listensCount, requestingUserId);
        }
    }
}
