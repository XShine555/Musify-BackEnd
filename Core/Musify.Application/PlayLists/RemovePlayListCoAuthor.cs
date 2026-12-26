using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union RemovePlayListCoAuthorResult(Success, NotFound, Forbidden, Conflict, Failure);

    public record RemovePlayListCoAuthorCommand(long UserId, Guid PlayListId, long CoAuthorUserId)
        : ICommand<RemovePlayListCoAuthorResult>;

    public class RemovePlayListCoAuthorCommandHandler(
        IDatabase database,
        NotificationPublisher notificationPublisher,
        ILogger<RemovePlayListCoAuthorCommandHandler> logger)
        : ICommandHandler<RemovePlayListCoAuthorCommand, RemovePlayListCoAuthorResult>
    {
        public async ValueTask<RemovePlayListCoAuthorResult> Handle(
            RemovePlayListCoAuthorCommand request,
            CancellationToken cancellationToken)
        {
            var coAuthor = await database.PlayListCoAuthors
                .Include(item => item.PlayList)
                .SingleOrDefaultAsync(
                    item => item.PlayListId == request.PlayListId
                        && item.UserId == request.CoAuthorUserId
                        && item.PlayList.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (coAuthor == null)
            {
                logger.LogInformation(
                    "User {UserId} is not a co-author of playlist {PlayListId}",
                    request.CoAuthorUserId,
                    request.PlayListId);
                return new NotFound(
                    $"User {request.CoAuthorUserId} is not a co-author or invitee of playlist {request.PlayListId}");
            }

            var isOwner = PlayListAccess.IsOwner(coAuthor.PlayList, request.UserId);
            var isLeaving = request.UserId == request.CoAuthorUserId && coAuthor.Status == CoAuthorStatus.Accepted;
            if (!isOwner && !isLeaving)
            {
                logger.LogWarning(
                    "User {UserId} unauthorized to remove co-author {CoAuthorUserId} of playlist {PlayListId}",
                    request.UserId,
                    request.CoAuthorUserId,
                    request.PlayListId);
                return new Forbidden(
                    $"User {request.UserId} cannot remove user {request.CoAuthorUserId} from playlist {request.PlayListId}");
            }

            database.PlayListCoAuthors.Remove(coAuthor);

            if (coAuthor.Status == CoAuthorStatus.Accepted)
            {
                notificationPublisher.Publish(
                    isLeaving ? coAuthor.PlayList.UserId : request.CoAuthorUserId,
                    isLeaving ? NotificationType.CoAuthorLeft : NotificationType.CoAuthorRemoved,
                    request.UserId,
                    NotificationResourceKind.PlayList,
                    coAuthor.PlayListId,
                    coAuthor.PlayList.Name);
            }
            else
            {
                await notificationPublisher.WithdrawInvitationAsync(
                    request.CoAuthorUserId,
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
                    request.PlayListId);

                var stillExists = await database.PlayListCoAuthors.AnyAsync(item => item.Id == coAuthor.Id, cancellationToken);
                if (!stillExists)
                {
                    return new NotFound(
                        $"User {request.CoAuthorUserId} is not a co-author or invitee of playlist {request.PlayListId}");
                }

                return new Conflict(
                    $"Co-author {request.CoAuthorUserId} of playlist {request.PlayListId} was changed by another request. Try again.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to remove co-author {CoAuthorUserId} of playlist {PlayListId}",
                    request.CoAuthorUserId,
                    request.PlayListId);
                return new Failure(
                    $"Failed to remove user {request.CoAuthorUserId} from playlist {request.PlayListId}");
            }

            logger.LogInformation(
                "User {UserId} removed co-author {CoAuthorUserId} of playlist {PlayListId}",
                request.UserId,
                request.CoAuthorUserId,
                request.PlayListId);
            return new Success();
        }
    }
}
