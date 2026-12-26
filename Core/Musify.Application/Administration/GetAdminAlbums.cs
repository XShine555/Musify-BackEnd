using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Administration
{
    public union GetAdminAlbumsResult(PaginatedResponse<AdminAlbumApplicationResponse>, ValidationFailed);

    public record GetAdminAlbumsQuery(string? Search, int PageNumber, int PageSize)
        : IQuery<GetAdminAlbumsResult>;

    public class GetAdminAlbumsQueryHandler(IDatabase database)
        : IQueryHandler<GetAdminAlbumsQuery, GetAdminAlbumsResult>
    {
        public async ValueTask<GetAdminAlbumsResult> Handle(
            GetAdminAlbumsQuery request,
            CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var albumsQuery = database.Albums
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var normalizedSearch = request.Search.Trim().ToUpperInvariant();
                albumsQuery = albumsQuery.Where(album =>
                    album.NormalizedTitle.Contains(normalizedSearch)
                    || album.Owner.NormalizedName.Contains(normalizedSearch));
            }

            var totalCount = await albumsQuery.CountAsync(cancellationToken);

            var pagedEntities = await albumsQuery
                .OrderByDescending(album => album.CreatedAt)
                .ThenBy(album => album.Id)
                .Select(album => new
                {
                    Album = album,
                    OwnerName = album.Owner.Name,
                    TrackCount = album.AlbumTracks.Count(albumTrack =>
                        albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active)
                })
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var page = new StaticPagedList<AdminAlbumApplicationResponse>(
                pagedEntities.Select(entry =>
                    AdminAlbumApplicationResponse.FromEntity(entry.Album, entry.OwnerName, entry.TrackCount)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<AdminAlbumApplicationResponse>.FromPagedList(page);
        }
    }
}
