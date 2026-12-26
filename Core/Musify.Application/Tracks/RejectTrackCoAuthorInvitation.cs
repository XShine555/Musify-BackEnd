using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union RejectTrackCoAuthorInvitationResult(Success, NotFound, Conflict, Failure);

    public record RejectTrackCoAuthorInvitationCommand(long UserId, Guid TrackId)
        : ICommand<RejectTrackCoAuthorInvitationResult>;

    public class RejectTrackCoAuthorInvitationCommandHandler(
        IDatabase database,
        NotificationPublisher notificationPublisher,
        ILogger<RejectTrackCoAuthorInvitationCommandHandler> logger)
        : ICommandHandler<RejectTrackCoAuthorInvitationCommand, RejectTrackCoAuthorInvitationResult>
    {
        public async ValueTask<RejectTrackCoAuthorInvitationResult> Handle(
            RejectTrackCoAuthorInvitationCommand request,
            CancellationToken cancellationToken)
        {
            var coAuthor = await database.TrackCoAuthors
                .Include(item => item.Track)
                .SingleOrDefaultAsync(
                    item => item.TrackId == request.TrackId
                        && item.UserId == request.UserId
                        && item.Track.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (coAuthor == null)
            {
                logger.LogInformation(
                    "Invitation of user {UserId} to track {TrackId} not found",
                    request.UserId,
                    request.TrackId);
                return new NotFound($"Invitation of user {request.UserId} to track {request.TrackId} not found");
            }

            if (coAuthor.Status == CoAuthorStatus.Accepted)
            {
                logger.LogInformation(
                    "User {UserId} already accepted the invitation to track {TrackId}",
                    request.UserId,
                    request.TrackId);
                return new Conflict(
                    $"User {request.UserId} already accepted the invitation to track {request.TrackId}");
            }

            database.TrackCoAuthors.Remove(coAuthor);
            notificationPublisher.Publish(
                coAuthor.Track.OwnerUserId,
                NotificationType.CoAuthorInvitationRejected,
                request.UserId,
                NotificationResourceKind.Track,
                coAuthor.TrackId,
                coAuthor.Track.Title);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation(
                    "Co-author {UserId} of track {TrackId} was changed by another request",
                    coAuthor.UserId,
                    request.TrackId);

                var stillExists = await database.TrackCoAuthors.AnyAsync(item => item.Id == coAuthor.Id, cancellationToken);
                if (!stillExists)
                {
                    return new NotFound(
                        $"Invitation of user {request.UserId} to track {request.TrackId} not found");
                }

                return new Conflict(
                    $"User {request.UserId} already accepted the invitation to track {request.TrackId}");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to reject the invitation of user {UserId} to track {TrackId}",
                    request.UserId,
                    request.TrackId);
                return new Failure(
                    $"Failed to reject the invitation of user {request.UserId} to track {request.TrackId}");
            }

            logger.LogInformation(
                "User {UserId} rejected the invitation to track {TrackId}",
                request.UserId,
                request.TrackId);
            return new Success();
        }
    }
}
