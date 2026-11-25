using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Administration
{
    public union GetAdminTracksResult(PaginatedResponse<AdminTrackApplicationResponse>, ValidationFailed);

    public record GetAdminTracksQuery(string? Search, long? OwnerUserId, int PageNumber, int PageSize)
        : IQuery<GetAdminTracksResult>;

    public class GetAdminTracksQueryHandler(IDatabase database)
        : IQueryHandler<GetAdminTracksQuery, GetAdminTracksResult>
    {
        public async ValueTask<GetAdminTracksResult> Handle(GetAdminTracksQuery request, CancellationToken cancellationToken)
        {
            var pagingError = AdminPaging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var tracksQuery = database.Tracks
                .AsNoTracking()
                .Include(track => track.Owner)
                .Include(track => track.Tags)
                .IncludeAcceptedCoAuthors()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var normalizedSearch = request.Search.Trim().ToUpperInvariant();
                tracksQuery = tracksQuery.Where(track =>
                    track.NormalizedTitle.Contains(normalizedSearch)
                    || track.Owner.NormalizedName.Contains(normalizedSearch));
            }

            if (request.OwnerUserId.HasValue)
            {
                var ownerUserId = request.OwnerUserId.Value;
                tracksQuery = tracksQuery.Where(track => track.OwnerUserId == ownerUserId);
            }

            var totalCount = await tracksQuery.CountAsync(cancellationToken);

            var pagedTracks = await tracksQuery
                .OrderByDescending(track => track.CreatedAt)
                .ThenBy(track => track.Id)
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var page = new StaticPagedList<AdminTrackApplicationResponse>(
                pagedTracks.Select(AdminTrackApplicationResponse.FromEntity),
                pagedTracks.PageNumber, pagedTracks.PageSize, pagedTracks.TotalItemCount);

            return PaginatedResponse<AdminTrackApplicationResponse>.FromPagedList(page);
        }
    }
}
