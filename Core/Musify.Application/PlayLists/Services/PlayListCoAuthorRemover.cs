using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists.Services
{
    public union PlayListCoAuthorRemovalResult(Success, NotFound, Conflict, Failure);

    /// <summary>
    /// What removing a co-author or an invitation does, the same for the owner, the co-author and an administrator.
    /// Each use case checks its own permissions first.
    /// </summary>
    public class PlayListCoAuthorRemover(
        IDatabase database,
        NotificationPublisher notificationPublisher,
        ILogger<PlayListCoAuthorRemover> logger)
    {
        /// <summary>Returns the co-author or invitee with the playlist, or null when there is none to remove.</summary>
        public async Task<PlayListCoAuthor?> FindAsync(Guid playListId, long userId, CancellationToken cancellationToken)
        {
            var coAuthor = await database.PlayListCoAuthors
                .Include(item => item.PlayList)
                .SingleOrDefaultAsync(
                    item => item.PlayListId == playListId
                        && item.UserId == userId
                        && item.PlayList.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (coAuthor == null)
                logger.LogInformation("User {UserId} is not a co-author of playlist {PlayListId}", userId, playListId);

            return coAuthor;
        }

        public static NotFound CreateNotFound(Guid playListId, long userId) =>
            new NotFound($"User {userId} is not a co-author or invitee of playlist {playListId}");

        /// <summary>Removes the co-author and saves every pending change of the scoped database.</summary>
        /// <param name="isLeaving">The co-author does it, so the owner is told instead of the co-author.</param>
        public async Task<PlayListCoAuthorRemovalResult> RemoveAsync(
            PlayListCoAuthor coAuthor,
            long actorUserId,
            bool isLeaving,
            CancellationToken cancellationToken)
        {
            database.PlayListCoAuthors.Remove(coAuthor);

            if (coAuthor.Status == CoAuthorStatus.Accepted)
            {
                notificationPublisher.Publish(
                    isLeaving ? coAuthor.PlayList.UserId : coAuthor.UserId,
                    isLeaving ? NotificationType.CoAuthorLeft : NotificationType.CoAuthorRemoved,
                    actorUserId,
                    NotificationResourceKind.PlayList,
                    coAuthor.PlayListId,
                    coAuthor.PlayList.Name);
            }
            else
            {
                await notificationPublisher.WithdrawInvitationAsync(
                    coAuthor.UserId,
                    NotificationResourceKind.PlayList,
                    coAuthor.PlayListId,
                    cancellationToken);
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation(
                    "Co-author {UserId} of playlist {PlayListId} was changed by another request",
                    coAuthor.UserId,
                    coAuthor.PlayListId);

                var stillExists = await database.PlayListCoAuthors.AnyAsync(item => item.Id == coAuthor.Id, cancellationToken);
                if (!stillExists)
                    return CreateNotFound(coAuthor.PlayListId, coAuthor.UserId);

                return new Conflict(
                    $"Co-author {coAuthor.UserId} of playlist {coAuthor.PlayListId} was changed by another request. Try again.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to remove co-author {CoAuthorUserId} of playlist {PlayListId} for user {ActorUserId}",
                    coAuthor.UserId,
                    coAuthor.PlayListId,
                    actorUserId);
                return new Failure($"Failed to remove user {coAuthor.UserId} from playlist {coAuthor.PlayListId}");
            }

            logger.LogInformation(
                "User {ActorUserId} removed co-author {CoAuthorUserId} of playlist {PlayListId}",
                actorUserId,
                coAuthor.UserId,
                coAuthor.PlayListId);
            return new Success();
        }
    }
}
