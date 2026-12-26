using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union RemoveTrackCoAuthorResult(Success, NotFound, Forbidden, Conflict, Failure);

    public record RemoveTrackCoAuthorCommand(long UserId, Guid TrackId, long CoAuthorUserId)
        : ICommand<RemoveTrackCoAuthorResult>;

    public class RemoveTrackCoAuthorCommandHandler(
        IDatabase database,
        NotificationPublisher notificationPublisher,
        ILogger<RemoveTrackCoAuthorCommandHandler> logger)
        : ICommandHandler<RemoveTrackCoAuthorCommand, RemoveTrackCoAuthorResult>
    {
        public async ValueTask<RemoveTrackCoAuthorResult> Handle(
            RemoveTrackCoAuthorCommand request,
            CancellationToken cancellationToken)
        {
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

            var isOwner = TrackAccess.IsOwner(coAuthor.Track, request.UserId);
            var isLeaving = request.UserId == request.CoAuthorUserId && coAuthor.Status == CoAuthorStatus.Accepted;
            if (!isOwner && !isLeaving)
            {
                logger.LogWarning(
                    "User {UserId} unauthorized to remove co-author {CoAuthorUserId} of track {TrackId}",
                    request.UserId,
                    request.CoAuthorUserId,
                    request.TrackId);
                return new Forbidden(
                    $"User {request.UserId} cannot remove user {request.CoAuthorUserId} from track {request.TrackId}");
            }

            database.TrackCoAuthors.Remove(coAuthor);

            if (coAuthor.Status == CoAuthorStatus.Accepted)
            {
                var libraryEntries = await database.UserHasTracks
                    .Where(item => item.UserId == request.CoAuthorUserId && item.TrackId == request.TrackId)
                    .ToListAsync(cancellationToken);
                database.UserHasTracks.RemoveRange(libraryEntries);

                notificationPublisher.Publish(
                    isLeaving ? coAuthor.Track.OwnerUserId : request.CoAuthorUserId,
                    isLeaving ? NotificationType.CoAuthorLeft : NotificationType.CoAuthorRemoved,
                    request.UserId,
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
                    "Failed to remove co-author {CoAuthorUserId} of track {TrackId}",
                    request.CoAuthorUserId,
                    request.TrackId);
                return new Failure($"Failed to remove user {request.CoAuthorUserId} from track {request.TrackId}");
            }

            logger.LogInformation(
                "User {UserId} removed co-author {CoAuthorUserId} of track {TrackId}",
                request.UserId,
                request.CoAuthorUserId,
                request.TrackId);
            return new Success();
        }
    }
}
