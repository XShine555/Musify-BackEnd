using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Albums
{
    public union GetAlbumsResult(AlbumsSearchResponse, ValidationFailed);

    public record GetAlbumsQuery(string? Title, int PageNumber, int PageSize)
        : IQuery<GetAlbumsResult>;

    public class GetAlbumsQueryHandler(IDatabase database)
        : IQueryHandler<GetAlbumsQuery, GetAlbumsResult>
    {
        public async ValueTask<GetAlbumsResult> Handle(GetAlbumsQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var albumsQuery = database.Albums
                .AsNoTracking()
                .AsQueryable();

            var normalizedTitle = request.Title?.Trim().ToUpperInvariant() ?? string.Empty;
            if (normalizedTitle != string.Empty)
                albumsQuery = albumsQuery.Where(album => album.NormalizedTitle.Contains(normalizedTitle));

            var totalCount = await albumsQuery.CountAsync(cancellationToken);

            var pagedEntities = await albumsQuery
                .OrderByDescending(album => normalizedTitle != string.Empty && album.NormalizedTitle == normalizedTitle)
                .ThenByDescending(album =>
                    normalizedTitle != string.Empty && album.NormalizedTitle.StartsWith(normalizedTitle))
                .ThenByDescending(album => album.CreatedAt)
                .ThenBy(album => album.Id)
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
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var items = pagedEntities
                .Select(entry => AlbumSearchItemResponse.FromAlbum(
                    AlbumApplicationResponse.FromEntity(
                        entry.Album,
                        entry.OwnerName,
                        entry.TrackCount,
                        entry.CoverTrackIds)))
                .ToList();

            return new AlbumsSearchResponse(
                items,
                pagedEntities.PageNumber,
                pagedEntities.PageSize,
                pagedEntities.PageCount,
                pagedEntities.TotalItemCount,
                pagedEntities.HasPreviousPage,
                pagedEntities.HasNextPage);
        }
    }
}
