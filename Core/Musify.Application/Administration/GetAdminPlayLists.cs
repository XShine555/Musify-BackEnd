using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Administration
{
    public union GetAdminPlayListsResult(PaginatedResponse<AdminPlayListApplicationResponse>, ValidationFailed);

    public record GetAdminPlayListsQuery(string? Search, int PageNumber, int PageSize)
        : IQuery<GetAdminPlayListsResult>;

    public class GetAdminPlayListsQueryHandler(IDatabase database)
        : IQueryHandler<GetAdminPlayListsQuery, GetAdminPlayListsResult>
    {
        public async ValueTask<GetAdminPlayListsResult> Handle(
            GetAdminPlayListsQuery request,
            CancellationToken cancellationToken)
        {
            var pagingError = AdminPaging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var playListsQuery = database.PlayLists
                .AsNoTracking()
                .IncludeAcceptedCoAuthors()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var normalizedSearch = request.Search.Trim().ToUpperInvariant();
                playListsQuery = playListsQuery.Where(playList =>
                    playList.NormalizedName.Contains(normalizedSearch)
                    || playList.User.NormalizedName.Contains(normalizedSearch));
            }

            var totalCount = await playListsQuery.CountAsync(cancellationToken);

            var pagedEntities = await playListsQuery
                .OrderByDescending(playList => playList.CreatedAt)
                .ThenBy(playList => playList.Id)
                .Select(playList => new
                {
                    PlayList = playList,
                    OwnerName = playList.User.Name,
                    TrackCount = playList.PlayListTracks.Count(link =>
                        link.Track.LifeCycleStatus == LifeCycleStatus.Active)
                })
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var page = new StaticPagedList<AdminPlayListApplicationResponse>(
                pagedEntities.Select(entry =>
                    AdminPlayListApplicationResponse.FromEntity(entry.PlayList, entry.OwnerName, entry.TrackCount)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<AdminPlayListApplicationResponse>.FromPagedList(page);
        }
    }
}
