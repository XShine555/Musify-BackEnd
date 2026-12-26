using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Albums
{
    public union GetAlbumTracksResult(PaginatedResponse<TrackApplicationResponse>, NotFound, ValidationFailed);

    public record GetAlbumTracksQuery(
        Guid AlbumId,
        int PageNumber,
        int PageSize,
        long? RequestingUserId)
        : IQuery<GetAlbumTracksResult>;

    public class GetAlbumTracksQueryHandler(IDatabase database)
        : IQueryHandler<GetAlbumTracksQuery, GetAlbumTracksResult>
    {
        public async ValueTask<GetAlbumTracksResult> Handle(GetAlbumTracksQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var albumExists = await database.Albums
                .AsNoTracking()
                .AnyAsync(album => album.Id == request.AlbumId, cancellationToken);
            if (!albumExists)
                return new NotFound($"Album {request.AlbumId} not found");

            var tracksQuery = database.AlbumHasTracks
                .AsNoTracking()
                .Include(albumTrack => albumTrack.Track.Owner)
                .Include(albumTrack => albumTrack.Track.Tags)
                .Include(albumTrack => albumTrack.Track.AlbumTracks)
                .ThenInclude(entry => entry.Album)
                .Include(albumTrack => albumTrack.Track.CoAuthors.Where(c => c.Status == CoAuthorStatus.Accepted))
                .ThenInclude(c => c.User)
                .Where(albumTrack => albumTrack.AlbumId == request.AlbumId)
                .Where(albumTrack => albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active);

            var totalCount = await tracksQuery.CountAsync(cancellationToken);

            var pagedEntities = await tracksQuery
                .OrderBy(albumTrack => albumTrack.TrackNumber)
                .ThenBy(albumTrack => albumTrack.Id)
                .Select(albumTrack => new { albumTrack.Track, ListensCount = albumTrack.Track.ListeningHistories.Count(l => l.IsCounted) })
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var pagedTracks = new StaticPagedList<TrackApplicationResponse>(
                pagedEntities.Select(entry => TrackApplicationResponse.FromEntity(entry.Track, entry.ListensCount, request.RequestingUserId)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<TrackApplicationResponse>.FromPagedList(pagedTracks);
        }
    }
}
