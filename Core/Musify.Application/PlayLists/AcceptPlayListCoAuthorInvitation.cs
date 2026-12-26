using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union AcceptPlayListCoAuthorInvitationResult(
        CoAuthorMemberApplicationResponse,
        NotFound,
        Conflict,
        Failure);

    public record AcceptPlayListCoAuthorInvitationCommand(long UserId, Guid PlayListId)
        : ICommand<AcceptPlayListCoAuthorInvitationResult>;

    public class AcceptPlayListCoAuthorInvitationCommandHandler(
        IDatabase database,
        NotificationPublisher notificationPublisher,
        TimeProvider timeProvider,
        ILogger<AcceptPlayListCoAuthorInvitationCommandHandler> logger)
        : ICommandHandler<AcceptPlayListCoAuthorInvitationCommand, AcceptPlayListCoAuthorInvitationResult>
    {
        public async ValueTask<AcceptPlayListCoAuthorInvitationResult> Handle(
            AcceptPlayListCoAuthorInvitationCommand request,
            CancellationToken cancellationToken)
        {
            var coAuthor = await database.PlayListCoAuthors
                .Include(item => item.PlayList)
                .Include(item => item.User)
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

            coAuthor.Status = CoAuthorStatus.Accepted;
            coAuthor.AcceptedAt = timeProvider.GetUtcNow().UtcDateTime;
            notificationPublisher.Publish(
                coAuthor.PlayList.UserId,
                NotificationType.CoAuthorInvitationAccepted,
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
                    "Failed to accept the invitation of user {UserId} to playlist {PlayListId}",
                    request.UserId,
                    request.PlayListId);
                return new Failure(
                    $"Failed to accept the invitation of user {request.UserId} to playlist {request.PlayListId}");
            }

            logger.LogInformation(
                "User {UserId} accepted the invitation to playlist {PlayListId}",
                request.UserId,
                request.PlayListId);
            return CoAuthorMemberApplicationResponse.FromEntity(coAuthor);
        }
    }
}
