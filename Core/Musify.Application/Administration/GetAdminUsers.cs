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
    public union GetAdminUsersResult(PaginatedResponse<AdminUserApplicationResponse>, ValidationFailed);

    public record GetAdminUsersQuery(string? Search, int PageNumber, int PageSize)
        : IQuery<GetAdminUsersResult>;

    public class GetAdminUsersQueryHandler(IDatabase database)
        : IQueryHandler<GetAdminUsersQuery, GetAdminUsersResult>
    {
        public async ValueTask<GetAdminUsersResult> Handle(GetAdminUsersQuery request, CancellationToken cancellationToken)
        {
            var pagingError = AdminPaging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var usersQuery = database.Users
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var normalizedSearch = request.Search.Trim().ToUpperInvariant();
                usersQuery = usersQuery.Where(user => user.NormalizedName.Contains(normalizedSearch));
            }

            var totalCount = await usersQuery.CountAsync(cancellationToken);

            var pagedUsers = await usersQuery
                .OrderBy(user => user.Name)
                .ThenBy(user => user.Id)
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var page = new StaticPagedList<AdminUserApplicationResponse>(
                pagedUsers.Select(AdminUserApplicationResponse.FromEntity),
                pagedUsers.PageNumber, pagedUsers.PageSize, pagedUsers.TotalItemCount);

            return PaginatedResponse<AdminUserApplicationResponse>.FromPagedList(page);
        }
    }
}
