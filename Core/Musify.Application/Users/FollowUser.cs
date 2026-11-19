using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Users;

namespace Musify.Application.Users
{
    public union FollowUserResult(Success, NotFound, ValidationFailed) : IAppResult<Success>;

    public record FollowUserCommand(long FollowerId, long FollowedId) : ICommand<FollowUserResult>;

    public class FollowUserCommandHandler(
        IDatabase database,
        ILogger<FollowUserCommandHandler> logger,
        TimeProvider timeProvider)
        : ICommandHandler<FollowUserCommand, FollowUserResult>
    {
        public async ValueTask<FollowUserResult> Handle(FollowUserCommand request, CancellationToken cancellationToken)
        {
            if (request.FollowerId == request.FollowedId)
            {
                return new ValidationFailed("A user cannot follow themselves.");
            }

            var followedExists = await database.Users
                .AsNoTracking()
                .AnyAsync(u => u.Id == request.FollowedId, cancellationToken);
            if (!followedExists)
            {
                logger.LogInformation("User {FollowedId} not found", request.FollowedId);
                return new NotFound($"User {request.FollowedId} not found");
            }

            var alreadyFollowing = await database.UserFollows
                .AsNoTracking()
                .AnyAsync(f => f.FollowerId == request.FollowerId && f.FollowedId == request.FollowedId, cancellationToken);
            if (alreadyFollowing)
                return new Success();

            var follow = new UserFollow
            {
                CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
                FollowerId = request.FollowerId,
                FollowedId = request.FollowedId
            };

            await database.UserFollows.AddAsync(follow, cancellationToken);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (database.IsUniqueConstraintViolation(exception))
            {
                database.UserFollows.Entry(follow).State = EntityState.Detached;
                logger.LogInformation("User {FollowerId} already follows user {FollowedId}", request.FollowerId, request.FollowedId);
                return new Success();
            }

            logger.LogInformation("User {FollowerId} followed user {FollowedId}", request.FollowerId, request.FollowedId);

            return new Success();
        }
    }
}
