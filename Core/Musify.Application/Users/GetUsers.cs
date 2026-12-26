using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Users.Responses;
using X.PagedList.EF;

namespace Musify.Application.Users
{
    public union GetUsersResult(PaginatedResponse<UserSummaryResponse>, ValidationFailed);

    public record GetUsersQuery(int PageNumber, int PageSize, string? UsernameSearch, long? ViewerId = null)
        : IQuery<GetUsersResult>;

    public class GetUsersQueryHandler(IDatabase database)
        : IQueryHandler<GetUsersQuery, GetUsersResult>
    {
        public async ValueTask<GetUsersResult> Handle(GetUsersQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var usersQuery = database.Users
                .AsNoTracking()
                .AsQueryable();

            var normalizedUsername = request.UsernameSearch?.Trim().ToUpperInvariant() ?? string.Empty;
            if (normalizedUsername != string.Empty)
                usersQuery = usersQuery.Where(u => u.NormalizedName.Contains(normalizedUsername));

            var totalCount = await usersQuery.CountAsync(cancellationToken);
            var viewerId = request.ViewerId;
            var pagedUsers = await usersQuery
                .OrderByDescending(u => normalizedUsername != string.Empty && u.NormalizedName == normalizedUsername)
                .ThenByDescending(u =>
                    normalizedUsername != string.Empty && u.NormalizedName.StartsWith(normalizedUsername))
                .ThenBy(u => u.Name)
                .ThenBy(u => u.Id)
                .Select(u => new UserSummaryResponse(
                    u.Id,
                    u.Name,
                    u.FirstName,
                    u.SecondName,
                    u.ProfilePictureUrl,
                    database.UserFollows.Count(f => f.FollowedId == u.Id),
                    viewerId != null && database.UserFollows.Any(f => f.FollowerId == viewerId && f.FollowedId == u.Id)))
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            return PaginatedResponse<UserSummaryResponse>.FromPagedList(pagedUsers);
        }
    }
}
