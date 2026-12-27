using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums.Responses;
using Musify.Application.Albums.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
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
                .SelectRow()
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var items = pagedEntities
                .Select(row => AlbumSearchItemResponse.FromAlbum(row.ToResponse()))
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
