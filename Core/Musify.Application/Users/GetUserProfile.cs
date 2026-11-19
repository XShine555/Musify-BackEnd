using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Users.Responses;

namespace Musify.Application.Users
{
    public union GetUserProfileResult(UserProfileResponse, NotFound) : IAppResult<UserProfileResponse>;

    public record GetUserProfileQuery(long UserId, long? ViewerId = null) : IQuery<GetUserProfileResult>;

    public class GetUserProfileQueryHandler(IDatabase database)
        : IQueryHandler<GetUserProfileQuery, GetUserProfileResult>
    {
        public async ValueTask<GetUserProfileResult> Handle(GetUserProfileQuery request, CancellationToken cancellationToken)
        {
            var user = await database.Users
                .AsNoTracking()
                .Where(u => u.Id == request.UserId)
                .Select(u => new
                {
                    u.Id,
                    u.Name,
                    u.FirstName,
                    u.SecondName,
                    u.ProfilePictureUrl,
                    u.CreatedAt
                })
                .SingleOrDefaultAsync(cancellationToken);

            if (user == null)
                return new NotFound($"User {request.UserId} not found");

            var followersCount = await database.UserFollows
                .AsNoTracking()
                .CountAsync(f => f.FollowedId == request.UserId, cancellationToken);

            var followingCount = await database.UserFollows
                .AsNoTracking()
                .CountAsync(f => f.FollowerId == request.UserId, cancellationToken);

            var viewerId = request.ViewerId;
            var isFollowing = viewerId != null
                && viewerId != request.UserId
                && await database.UserFollows
                    .AsNoTracking()
                    .AnyAsync(f => f.FollowerId == viewerId.Value && f.FollowedId == request.UserId, cancellationToken);

            var canViewFollowers = await FollowVisibility.CanViewFollowersAsync(
                database, request.ViewerId, request.UserId, cancellationToken);

            return new UserProfileResponse(
                user.Id,
                user.Name,
                user.FirstName,
                user.SecondName,
                user.ProfilePictureUrl,
                user.CreatedAt,
                followersCount,
                followingCount,
                isFollowing,
                canViewFollowers);
        }
    }
}
