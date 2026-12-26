using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union RejectPlayListCoAuthorInvitationResult(Success, NotFound, Conflict, Failure);

    public record RejectPlayListCoAuthorInvitationCommand(long UserId, Guid PlayListId)
        : ICommand<RejectPlayListCoAuthorInvitationResult>;

    public class RejectPlayListCoAuthorInvitationCommandHandler(
        IDatabase database,
        NotificationPublisher notificationPublisher,
        ILogger<RejectPlayListCoAuthorInvitationCommandHandler> logger)
        : ICommandHandler<RejectPlayListCoAuthorInvitationCommand, RejectPlayListCoAuthorInvitationResult>
    {
        public async ValueTask<RejectPlayListCoAuthorInvitationResult> Handle(
            RejectPlayListCoAuthorInvitationCommand request,
            CancellationToken cancellationToken)
        {
            var coAuthor = await database.PlayListCoAuthors
                .Include(item => item.PlayList)
                .SingleOrDefaultAsync(
                    item => item.PlayListId == request.PlayListId
                        && item.UserId == request.UserId
                        && item.PlayList.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (coAuthor == null)
            {
                logger.LogInformation(
                    "Invitation of user {UserId} to playlist {PlayListId} not found",
                    request.UserId,
                    request.PlayListId);
                return new NotFound(
                    $"Invitation of user {request.UserId} to playlist {request.PlayListId} not found");
            }

            if (coAuthor.Status == CoAuthorStatus.Accepted)
            {
                logger.LogInformation(
                    "User {UserId} already accepted the invitation to playlist {PlayListId}",
                    request.UserId,
                    request.PlayListId);
                return new Conflict(
                    $"User {request.UserId} already accepted the invitation to playlist {request.PlayListId}");
            }

            database.PlayListCoAuthors.Remove(coAuthor);
            notificationPublisher.Publish(
                coAuthor.PlayList.UserId,
                NotificationType.CoAuthorInvitationRejected,
                request.UserId,
                NotificationResourceKind.PlayList,
                coAuthor.PlayListId,
                coAuthor.PlayList.Name);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation(
                    "Co-author {UserId} of playlist {PlayListId} was changed by another request",
                    coAuthor.UserId,
                    request.PlayListId);

                var stillExists = await database.PlayListCoAuthors.AnyAsync(item => item.Id == coAuthor.Id, cancellationToken);
                if (!stillExists)
                {
                    return new NotFound(
                        $"Invitation of user {request.UserId} to playlist {request.PlayListId} not found");
                }

                return new Conflict(
                    $"User {request.UserId} already accepted the invitation to playlist {request.PlayListId}");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to reject the invitation of user {UserId} to playlist {PlayListId}",
                    request.UserId,
                    request.PlayListId);
                return new Failure(
                    $"Failed to reject the invitation of user {request.UserId} to playlist {request.PlayListId}");
            }

            logger.LogInformation(
                "User {UserId} rejected the invitation to playlist {PlayListId}",
                request.UserId,
                request.PlayListId);
            return new Success();
        }
    }
}
