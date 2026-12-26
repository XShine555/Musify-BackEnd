using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Users.Responses;
using X.PagedList.EF;

namespace Musify.Application.Users
{
    public union GetUserFollowingResult(PaginatedResponse<UserSummaryResponse>, NotFound, ValidationFailed);

    public record GetUserFollowingQuery(long? ViewerId, long UserId, int PageNumber, int PageSize)
        : IQuery<GetUserFollowingResult>;

    public class GetUserFollowingQueryHandler(IDatabase database)
        : IQueryHandler<GetUserFollowingQuery, GetUserFollowingResult>
    {
        public async ValueTask<GetUserFollowingResult> Handle(GetUserFollowingQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            if (!await database.Users.AnyAsync(u => u.Id == request.UserId, cancellationToken))
                return new NotFound($"User {request.UserId} not found");

            var followsQuery = database.UserFollows
                .AsNoTracking()
                .Where(f => f.FollowerId == request.UserId);

            var totalCount = await followsQuery.CountAsync(cancellationToken);
            var viewerId = request.ViewerId;

            var page = await followsQuery
                .OrderByDescending(f => f.CreatedAt)
                .ThenBy(f => f.Id)
                .Select(f => new UserSummaryResponse(
                    f.Followed.Id,
                    f.Followed.Name,
                    f.Followed.FirstName,
                    f.Followed.SecondName,
                    f.Followed.ProfilePictureUrl,
                    database.UserFollows.Count(v => v.FollowedId == f.FollowedId),
                    viewerId != null && database.UserFollows.Any(v => v.FollowerId == viewerId && v.FollowedId == f.FollowedId)))
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            return PaginatedResponse<UserSummaryResponse>.FromPagedList(page);
        }
    }
}
