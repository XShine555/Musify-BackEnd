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
    public union AdminRemoveTrackCoAuthorResult(Success, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminRemoveTrackCoAuthorCommand(long ActorUserId, Guid TrackId, long CoAuthorUserId, string Reason)
        : ICommand<AdminRemoveTrackCoAuthorResult>;

    public class AdminRemoveTrackCoAuthorCommandHandler(
        IDatabase database,
        AdminActivityRecorder activityRecorder,
        NotificationPublisher notificationPublisher,
        ILogger<AdminRemoveTrackCoAuthorCommandHandler> logger)
        : ICommandHandler<AdminRemoveTrackCoAuthorCommand, AdminRemoveTrackCoAuthorResult>
    {
        public async ValueTask<AdminRemoveTrackCoAuthorResult> Handle(
            AdminRemoveTrackCoAuthorCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var coAuthor = await database.TrackCoAuthors
                .Include(item => item.Track)
                .SingleOrDefaultAsync(
                    item => item.TrackId == request.TrackId
                        && item.UserId == request.CoAuthorUserId
                        && item.Track.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (coAuthor == null)
            {
                logger.LogInformation(
                    "User {UserId} is not a co-author of track {TrackId}",
                    request.CoAuthorUserId,
                    request.TrackId);
                return new NotFound(
                    $"User {request.CoAuthorUserId} is not a co-author or invitee of track {request.TrackId}");
            }

            database.TrackCoAuthors.Remove(coAuthor);

            if (coAuthor.Status == CoAuthorStatus.Accepted)
            {
                var libraryEntries = await database.UserHasTracks
                    .Where(item => item.UserId == request.CoAuthorUserId && item.TrackId == request.TrackId)
                    .ToListAsync(cancellationToken);
                database.UserHasTracks.RemoveRange(libraryEntries);

                notificationPublisher.Publish(
                    request.CoAuthorUserId,
                    NotificationType.CoAuthorRemoved,
                    request.ActorUserId,
                    NotificationResourceKind.Track,
                    coAuthor.TrackId,
                    coAuthor.Track.Title);
            }
            else
            {
                await notificationPublisher.WithdrawInvitationAsync(
                    request.CoAuthorUserId,
                    NotificationResourceKind.Track,
                    coAuthor.TrackId,
                    cancellationToken);
            }

            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.Track,
                coAuthor.TrackId,
                coAuthor.Track.Title,
                AdminChange.CoAuthorRemoved,
                request.Reason);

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
                        $"User {request.CoAuthorUserId} is not a co-author or invitee of track {request.TrackId}");
                }

                return new Conflict(
                    $"Co-author {request.CoAuthorUserId} of track {request.TrackId} was changed by another request. Try again.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to remove co-author {CoAuthorUserId} of track {TrackId} as administrator",
                    request.CoAuthorUserId,
                    request.TrackId);
                return new Failure($"Failed to remove user {request.CoAuthorUserId} from track {request.TrackId}");
            }

            logger.LogInformation(
                "Administrator {ActorUserId} removed co-author {CoAuthorUserId} of track {TrackId}",
                request.ActorUserId,
                request.CoAuthorUserId,
                request.TrackId);
            return new Success();
        }
    }
}
