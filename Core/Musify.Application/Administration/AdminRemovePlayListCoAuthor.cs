using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminRemovePlayListCoAuthorResult(Success, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminRemovePlayListCoAuthorCommand(
        long ActorUserId,
        Guid PlayListId,
        long CoAuthorUserId,
        string Reason)
        : ICommand<AdminRemovePlayListCoAuthorResult>;

    public class AdminRemovePlayListCoAuthorCommandHandler(
        IDatabase database,
        AdminActivityRecorder activityRecorder,
        NotificationPublisher notificationPublisher,
        ILogger<AdminRemovePlayListCoAuthorCommandHandler> logger)
        : ICommandHandler<AdminRemovePlayListCoAuthorCommand, AdminRemovePlayListCoAuthorResult>
    {
        public async ValueTask<AdminRemovePlayListCoAuthorResult> Handle(
            AdminRemovePlayListCoAuthorCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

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

            database.PlayListCoAuthors.Remove(coAuthor);

            if (coAuthor.Status == CoAuthorStatus.Accepted)
            {
                notificationPublisher.Publish(
                    request.CoAuthorUserId,
                    NotificationType.CoAuthorRemoved,
                    request.ActorUserId,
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

            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.PlayList,
                coAuthor.PlayListId,
                coAuthor.PlayList.Name,
                AdminChange.CoAuthorRemoved,
                request.Reason);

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
                    "Failed to remove co-author {CoAuthorUserId} of playlist {PlayListId} as administrator",
                    request.CoAuthorUserId,
                    request.PlayListId);
                return new Failure(
                    $"Failed to remove user {request.CoAuthorUserId} from playlist {request.PlayListId}");
            }

            logger.LogInformation(
                "Administrator {ActorUserId} removed co-author {CoAuthorUserId} of playlist {PlayListId}",
                request.ActorUserId,
                request.CoAuthorUserId,
                request.PlayListId);
            return new Success();
        }
    }
}
