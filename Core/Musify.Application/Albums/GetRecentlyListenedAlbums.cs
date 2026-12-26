using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public union GetRecentlyListenedAlbumsResult(IReadOnlyList<AlbumApplicationResponse>, ValidationFailed);

    public record GetRecentlyListenedAlbumsQuery(long UserId, int Limit)
        : IQuery<GetRecentlyListenedAlbumsResult>;

    public class GetRecentlyListenedAlbumsQueryHandler(IDatabase database)
        : IQueryHandler<GetRecentlyListenedAlbumsQuery, GetRecentlyListenedAlbumsResult>
    {
        public async ValueTask<GetRecentlyListenedAlbumsResult> Handle(GetRecentlyListenedAlbumsQuery request, CancellationToken cancellationToken)
        {
            var limitError = Paging.ValidateLimit(request.Limit);
            if (limitError != null)
                return limitError;

            var listenedTrackIds = database.ListeningHistories
                .AsNoTracking()
                .Where(history => history.UserId == request.UserId && history.IsCounted);

            var ranked = await database.AlbumHasTracks
                .AsNoTracking()
                .Join(
                    listenedTrackIds,
                    albumTrack => albumTrack.TrackId,
                    history => history.TrackId,
                    (albumTrack, history) => new { albumTrack.AlbumId, history.ListenedAt })
                .GroupBy(entry => entry.AlbumId)
                .Select(group => new { AlbumId = group.Key, LastListenedAt = group.Max(entry => entry.ListenedAt) })
                .OrderByDescending(entry => entry.LastListenedAt)
                .ThenBy(entry => entry.AlbumId)
                .Take(request.Limit)
                .ToListAsync(cancellationToken);

            if (ranked.Count == 0)
                return new List<AlbumApplicationResponse>();

            var albumIds = ranked.Select(entry => entry.AlbumId).ToList();

            var albums = await database.Albums
                .AsNoTracking()
                .Where(album => albumIds.Contains(album.Id))
                .Select(album => new
                {
                    Album = album,
                    OwnerName = album.Owner.Name,
                    TrackCount = album.AlbumTracks.Count(albumTrack =>
                        albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active),
                    CoverTrackIds = album.AlbumTracks
                        .Where(albumTrack => albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active)
                        .OrderBy(albumTrack => albumTrack.TrackNumber)
                        .Take(AlbumApplicationResponse.CoverTrackCount)
                        .Select(albumTrack => albumTrack.TrackId)
                        .ToList()
                })
                .ToDictionaryAsync(entry => entry.Album.Id, cancellationToken);

            return ranked
                .Where(entry => albums.ContainsKey(entry.AlbumId))
                .Select(entry => albums[entry.AlbumId])
                .Select(entry => AlbumApplicationResponse.FromEntity(
                    entry.Album,
                    entry.OwnerName,
                    entry.TrackCount,
                    entry.CoverTrackIds))
                .ToList();
        }
    }
}
