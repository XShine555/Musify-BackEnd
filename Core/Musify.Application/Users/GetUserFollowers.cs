using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Users.Responses;
using X.PagedList.EF;

namespace Musify.Application.Users
{
    public union GetUserFollowersResult(PaginatedResponse<UserSummaryResponse>, NotFound, Forbidden, ValidationFailed);

    public record GetUserFollowersQuery(long? ViewerId, long UserId, int PageNumber, int PageSize)
        : IQuery<GetUserFollowersResult>;

    public class GetUserFollowersQueryHandler(IDatabase database)
        : IQueryHandler<GetUserFollowersQuery, GetUserFollowersResult>
    {
        public async ValueTask<GetUserFollowersResult> Handle(GetUserFollowersQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            if (!await database.Users.AnyAsync(u => u.Id == request.UserId, cancellationToken))
                return new NotFound($"User {request.UserId} not found");

            if (!await FollowVisibility.CanViewFollowersAsync(database, request.ViewerId, request.UserId, cancellationToken))
            {
                return new Forbidden($"Followers of user {request.UserId} are not visible to viewer {request.ViewerId}");
            }

            var followsQuery = database.UserFollows
                .AsNoTracking()
                .Where(f => f.FollowedId == request.UserId);

            var totalCount = await followsQuery.CountAsync(cancellationToken);
            var viewerId = request.ViewerId;

            var page = await followsQuery
                .OrderByDescending(f => f.CreatedAt)
                .ThenBy(f => f.Id)
                .Select(f => new UserSummaryResponse(
                    f.Follower.Id,
                    f.Follower.Name,
                    f.Follower.FirstName,
                    f.Follower.SecondName,
                    f.Follower.ProfilePictureUrl,
                    database.UserFollows.Count(v => v.FollowedId == f.FollowerId),
                    viewerId != null && database.UserFollows.Any(v => v.FollowerId == viewerId && v.FollowedId == f.FollowerId)))
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            return PaginatedResponse<UserSummaryResponse>.FromPagedList(page);
        }
    }
}
