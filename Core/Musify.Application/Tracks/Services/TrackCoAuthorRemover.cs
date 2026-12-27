using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks.Services
{
    public union TrackCoAuthorRemovalResult(Success, NotFound, Conflict, Failure);

    /// <summary>
    /// What removing a co-author or an invitation does, the same for the owner, the co-author and an administrator.
    /// Each use case checks its own permissions first.
    /// </summary>
    public class TrackCoAuthorRemover(
        IDatabase database,
        NotificationPublisher notificationPublisher,
        ILogger<TrackCoAuthorRemover> logger)
    {
        /// <summary>Returns the co-author or invitee with the track, or null when there is none to remove.</summary>
        public async Task<TrackCoAuthor?> FindAsync(Guid trackId, long userId, CancellationToken cancellationToken)
        {
            var coAuthor = await database.TrackCoAuthors
                .Include(item => item.Track)
                .SingleOrDefaultAsync(
                    item => item.TrackId == trackId
                        && item.UserId == userId
                        && item.Track.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (coAuthor == null)
                logger.LogInformation("User {UserId} is not a co-author of track {TrackId}", userId, trackId);

            return coAuthor;
        }

        public static NotFound CreateNotFound(Guid trackId, long userId) =>
            new NotFound($"User {userId} is not a co-author or invitee of track {trackId}");

        /// <summary>Removes the co-author and saves every pending change of the scoped database.</summary>
        /// <param name="isLeaving">The co-author does it, so the owner is told instead of the co-author.</param>
        public async Task<TrackCoAuthorRemovalResult> RemoveAsync(
            TrackCoAuthor coAuthor,
            long actorUserId,
            bool isLeaving,
            CancellationToken cancellationToken)
        {
            database.TrackCoAuthors.Remove(coAuthor);

            if (coAuthor.Status == CoAuthorStatus.Accepted)
            {
                var libraryEntries = await database.UserHasTracks
                    .Where(item => item.UserId == coAuthor.UserId && item.TrackId == coAuthor.TrackId)
                    .ToListAsync(cancellationToken);
                database.UserHasTracks.RemoveRange(libraryEntries);

                notificationPublisher.Publish(
                    isLeaving ? coAuthor.Track.OwnerUserId : coAuthor.UserId,
                    isLeaving ? NotificationType.CoAuthorLeft : NotificationType.CoAuthorRemoved,
                    actorUserId,
                    NotificationResourceKind.Track,
                    coAuthor.TrackId,
                    coAuthor.Track.Title);
            }
            else
            {
                await notificationPublisher.WithdrawInvitationAsync(
                    coAuthor.UserId,
                    NotificationResourceKind.Track,
                    coAuthor.TrackId,
                    cancellationToken);
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation(
                    "Co-author {UserId} of track {TrackId} was changed by another request",
                    coAuthor.UserId,
                    coAuthor.TrackId);

                var stillExists = await database.TrackCoAuthors.AnyAsync(item => item.Id == coAuthor.Id, cancellationToken);
                if (!stillExists)
                    return CreateNotFound(coAuthor.TrackId, coAuthor.UserId);

                return new Conflict(
                    $"Co-author {coAuthor.UserId} of track {coAuthor.TrackId} was changed by another request. Try again.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to remove co-author {CoAuthorUserId} of track {TrackId} for user {ActorUserId}",
                    coAuthor.UserId,
                    coAuthor.TrackId,
                    actorUserId);
                return new Failure($"Failed to remove user {coAuthor.UserId} from track {coAuthor.TrackId}");
            }

            logger.LogInformation(
                "User {ActorUserId} removed co-author {CoAuthorUserId} of track {TrackId}",
                actorUserId,
                coAuthor.UserId,
                coAuthor.TrackId);
            return new Success();
        }
    }
}
