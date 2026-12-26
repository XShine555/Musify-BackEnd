using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Users
{
    public union UnfollowUserResult(Success);

    public record UnfollowUserCommand(long FollowerId, long FollowedId) : ICommand<UnfollowUserResult>;

    public class UnfollowUserCommandHandler(
        IDatabase database,
        ILogger<UnfollowUserCommandHandler> logger)
        : ICommandHandler<UnfollowUserCommand, UnfollowUserResult>
    {
        public async ValueTask<UnfollowUserResult> Handle(UnfollowUserCommand request, CancellationToken cancellationToken)
        {
            var follow = await database.UserFollows
                .SingleOrDefaultAsync(f => f.FollowerId == request.FollowerId && f.FollowedId == request.FollowedId, cancellationToken);

            if (follow == null)
                return new Success();

            database.UserFollows.Remove(follow);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                database.UserFollows.Entry(follow).State = EntityState.Detached;
                logger.LogInformation("User {FollowerId} had already unfollowed user {FollowedId}", request.FollowerId, request.FollowedId);
                return new Success();
            }

            logger.LogInformation("User {FollowerId} unfollowed user {FollowedId}", request.FollowerId, request.FollowedId);

            return new Success();
        }
    }
}
