using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union InviteTrackCoAuthorResult(
        CoAuthorMemberApplicationResponse,
        NotFound,
        Forbidden,
        Conflict,
        ValidationFailed,
        Failure);

    public record InviteTrackCoAuthorCommand(
        long UserId,
        Guid TrackId,
        long CoAuthorUserId)
        : ICommand<InviteTrackCoAuthorResult>;

    public class InviteTrackCoAuthorCommandHandler(
        IDatabase database,
        NotificationPublisher notificationPublisher,
        CoAuthorConfiguration coAuthorConfiguration,
        TimeProvider timeProvider,
        ILogger<InviteTrackCoAuthorCommandHandler> logger)
        : ICommandHandler<InviteTrackCoAuthorCommand, InviteTrackCoAuthorResult>
    {
        public async ValueTask<InviteTrackCoAuthorResult> Handle(
            InviteTrackCoAuthorCommand request,
            CancellationToken cancellationToken)
        {
            var track = await database.Tracks
                .SingleOrDefaultAsync(
                    item => item.Id == request.TrackId && item.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (track == null)
            {
                logger.LogInformation("Track {TrackId} not found", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }

            if (!TrackAccess.IsOwner(track, request.UserId))
            {
                logger.LogWarning(
                    "User {UserId} unauthorized to invite co-authors to track {TrackId}",
                    request.UserId,
                    request.TrackId);
                return new Forbidden($"User {request.UserId} is not the owner of track {request.TrackId}");
            }

            if (request.CoAuthorUserId == track.OwnerUserId)
            {
                logger.LogInformation(
                    "User {UserId} tried to invite the owner of track {TrackId}",
                    request.CoAuthorUserId,
                    request.TrackId);
                return new ValidationFailed($"User {request.CoAuthorUserId} already owns track {request.TrackId}");
            }

            var invitee = await database.Users
                .SingleOrDefaultAsync(user => user.Id == request.CoAuthorUserId, cancellationToken);
            if (invitee == null)
            {
                logger.LogInformation("User {UserId} not found", request.CoAuthorUserId);
                return new NotFound($"User {request.CoAuthorUserId} not found");
            }

            var existingUserIds = await database.TrackCoAuthors
                .AsNoTracking()
                .Where(coAuthor => coAuthor.TrackId == request.TrackId)
                .Select(coAuthor => coAuthor.UserId)
                .ToListAsync(cancellationToken);
            if (existingUserIds.Contains(request.CoAuthorUserId))
            {
                logger.LogInformation(
                    "User {UserId} is already invited to track {TrackId}",
                    request.CoAuthorUserId,
                    request.TrackId);
                return new Conflict(
                    $"User {request.CoAuthorUserId} is already a co-author or invitee of track {request.TrackId}");
            }

            if (existingUserIds.Count >= coAuthorConfiguration.MaximumPerResource)
            {
                logger.LogInformation("Track {TrackId} reached the co-author limit", request.TrackId);
                return new Conflict(
                    $"Track {request.TrackId} reached the limit of {coAuthorConfiguration.MaximumPerResource} co-authors");
            }

            var coAuthor = new TrackCoAuthor
            {
                TrackId = track.Id,
                UserId = invitee.Id,
                User = invitee,
                InvitedByUserId = request.UserId,
                Status = CoAuthorStatus.Pending,
                InvitedAt = timeProvider.GetUtcNow().UtcDateTime
            };
            database.TrackCoAuthors.Add(coAuthor);
            notificationPublisher.Publish(
                invitee.Id,
                NotificationType.CoAuthorInvitationReceived,
                request.UserId,
                NotificationResourceKind.Track,
                track.Id,
                track.Title);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (database.IsUniqueConstraintViolation(exception))
            {
                logger.LogInformation(
                    exception,
                    "User {UserId} was invited to track {TrackId} concurrently",
                    request.CoAuthorUserId,
                    request.TrackId);
                return new Conflict(
                    $"User {request.CoAuthorUserId} is already a co-author or invitee of track {request.TrackId}");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to invite user {UserId} to track {TrackId}",
                    request.CoAuthorUserId,
                    request.TrackId);
                return new Failure($"Failed to invite user {request.CoAuthorUserId} to track {request.TrackId}");
            }

            logger.LogInformation("Invited user {UserId} to track {TrackId}", request.CoAuthorUserId, request.TrackId);
            return CoAuthorMemberApplicationResponse.FromEntity(coAuthor);
        }
    }
}
