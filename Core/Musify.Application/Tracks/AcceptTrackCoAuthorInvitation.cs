using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union AcceptTrackCoAuthorInvitationResult(
        CoAuthorMemberApplicationResponse,
        NotFound,
        Conflict,
        Failure);

    public record AcceptTrackCoAuthorInvitationCommand(long UserId, Guid TrackId)
        : ICommand<AcceptTrackCoAuthorInvitationResult>;

    public class AcceptTrackCoAuthorInvitationCommandHandler(
        IDatabase database,
        NotificationPublisher notificationPublisher,
        TimeProvider timeProvider,
        ILogger<AcceptTrackCoAuthorInvitationCommandHandler> logger)
        : ICommandHandler<AcceptTrackCoAuthorInvitationCommand, AcceptTrackCoAuthorInvitationResult>
    {
        public async ValueTask<AcceptTrackCoAuthorInvitationResult> Handle(
            AcceptTrackCoAuthorInvitationCommand request,
            CancellationToken cancellationToken)
        {
            var coAuthor = await database.TrackCoAuthors
                .Include(item => item.Track)
                .Include(item => item.User)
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

            coAuthor.Status = CoAuthorStatus.Accepted;
            coAuthor.AcceptedAt = timeProvider.GetUtcNow().UtcDateTime;

            var hasTrack = await database.UserHasTracks
                .AnyAsync(item => item.UserId == request.UserId && item.TrackId == request.TrackId, cancellationToken);
            if (!hasTrack)
            {
                database.UserHasTracks.Add(new UserHasTrack
                {
                    UserId = request.UserId,
                    TrackId = request.TrackId
                });
            }

            notificationPublisher.Publish(
                coAuthor.Track.OwnerUserId,
                NotificationType.CoAuthorInvitationAccepted,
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
            catch (DbUpdateException exception) when (database.IsUniqueConstraintViolation(exception))
            {
                logger.LogInformation(
                    "User {UserId} accepted the invitation to track {TrackId} in another request",
                    request.UserId,
                    request.TrackId);
                return new Conflict(
                    $"User {request.UserId} already accepted the invitation to track {request.TrackId}");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to accept the invitation of user {UserId} to track {TrackId}",
                    request.UserId,
                    request.TrackId);
                return new Failure(
                    $"Failed to accept the invitation of user {request.UserId} to track {request.TrackId}");
            }

            logger.LogInformation(
                "User {UserId} accepted the invitation to track {TrackId}",
                request.UserId,
                request.TrackId);
            return CoAuthorMemberApplicationResponse.FromEntity(coAuthor);
        }
    }
}
