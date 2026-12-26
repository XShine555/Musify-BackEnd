using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Likes
{
    public union ToggleTrackLikeResult(bool, NotFound, Conflict);

    public record ToggleTrackLikeCommand(long UserId, Guid TrackId)
        : ICommand<ToggleTrackLikeResult>;

    public class ToggleTrackLikeCommandHandler(
        IDatabase database,
        ILogger<ToggleTrackLikeCommandHandler> logger,
        TimeProvider timeProvider)
        : ICommandHandler<ToggleTrackLikeCommand, ToggleTrackLikeResult>
    {
        public async ValueTask<ToggleTrackLikeResult> Handle(ToggleTrackLikeCommand request, CancellationToken cancellationToken)
        {
            var trackExists = await database.Tracks
                .AsNoTracking()
                .AnyAsync(t => t.Id == request.TrackId && t.LifeCycleStatus == LifeCycleStatus.Active, cancellationToken);
            if (!trackExists)
            {
                logger.LogInformation("Track {TrackId} not found", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }

            var existingLike = await database.TrackLikes
                .SingleOrDefaultAsync(like => like.UserId == request.UserId && like.TrackId == request.TrackId, cancellationToken);

            bool nowLiked;
            TrackLike changedLike;
            if (existingLike != null)
            {
                database.TrackLikes.Remove(existingLike);
                changedLike = existingLike;
                nowLiked = false;
            }
            else
            {
                changedLike = new TrackLike
                {
                    CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
                    UserId = request.UserId,
                    TrackId = request.TrackId
                };
                await database.TrackLikes.AddAsync(changedLike, cancellationToken);
                nowLiked = true;
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (!nowLiked)
            {
                database.TrackLikes.Entry(changedLike).State = EntityState.Detached;
                logger.LogInformation("User {UserId} had already unliked track {TrackId}", request.UserId, request.TrackId);
                return nowLiked;
            }
            catch (DbUpdateException exception) when (database.IsUniqueConstraintViolation(exception))
            {
                database.TrackLikes.Entry(changedLike).State = EntityState.Detached;
                logger.LogWarning("Concurrent like change for track {TrackId} by user {UserId}", request.TrackId, request.UserId);
                return new Conflict("The like was changed by a concurrent request. Try again.");
            }

            logger.LogInformation("User {UserId} {Action} track {TrackId}",
                request.UserId, nowLiked ? "liked" : "unliked", request.TrackId);

            return nowLiked;
        }
    }
}
