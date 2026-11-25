using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Administration
{
    public union GetAdminActivityResult(PaginatedResponse<AdminActivityApplicationResponse>, ValidationFailed);

    public record GetAdminActivityQuery(string? Search, int PageNumber, int PageSize)
        : IQuery<GetAdminActivityResult>;

    public class GetAdminActivityQueryHandler(IDatabase database)
        : IQueryHandler<GetAdminActivityQuery, GetAdminActivityResult>
    {
        public async ValueTask<GetAdminActivityResult> Handle(
            GetAdminActivityQuery request,
            CancellationToken cancellationToken)
        {
            var pagingError = AdminPaging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var activitiesQuery = database.AdminActivities
                .AsNoTracking()
                .Include(activity => activity.Actor)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var normalizedSearch = request.Search.Trim().ToUpperInvariant();
#pragma warning disable CA1304, CA1311, CA1862
                activitiesQuery = activitiesQuery.Where(activity =>
                    activity.ResourceName.ToUpper().Contains(normalizedSearch)
                    || activity.Reason.ToUpper().Contains(normalizedSearch)
                    || activity.Actor.NormalizedName.Contains(normalizedSearch));
#pragma warning restore CA1304, CA1311, CA1862
            }

            var totalCount = await activitiesQuery.CountAsync(cancellationToken);

            var pagedActivities = await activitiesQuery
                .OrderByDescending(activity => activity.OccurredAt)
                .ThenBy(activity => activity.Id)
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var page = new StaticPagedList<AdminActivityApplicationResponse>(
                pagedActivities.Select(AdminActivityApplicationResponse.FromEntity),
                pagedActivities.PageNumber, pagedActivities.PageSize, pagedActivities.TotalItemCount);

            return PaginatedResponse<AdminActivityApplicationResponse>.FromPagedList(page);
        }
    }
}
