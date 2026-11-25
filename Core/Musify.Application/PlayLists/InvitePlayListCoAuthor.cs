using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Notifications.Services;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union InvitePlayListCoAuthorResult(
        CoAuthorMemberApplicationResponse,
        NotFound,
        Forbidden,
        Conflict,
        ValidationFailed,
        Failure);

    public record InvitePlayListCoAuthorCommand(
        long UserId,
        Guid PlayListId,
        long CoAuthorUserId)
        : ICommand<InvitePlayListCoAuthorResult>;

    public class InvitePlayListCoAuthorCommandHandler(
        IDatabase database,
        NotificationPublisher notificationPublisher,
        CoAuthorConfiguration coAuthorConfiguration,
        TimeProvider timeProvider,
        ILogger<InvitePlayListCoAuthorCommandHandler> logger)
        : ICommandHandler<InvitePlayListCoAuthorCommand, InvitePlayListCoAuthorResult>
    {
        public async ValueTask<InvitePlayListCoAuthorResult> Handle(
            InvitePlayListCoAuthorCommand request,
            CancellationToken cancellationToken)
        {
            var playList = await database.PlayLists
                .SingleOrDefaultAsync(
                    item => item.Id == request.PlayListId && item.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);
            if (playList == null)
            {
                logger.LogInformation("Playlist {PlayListId} not found", request.PlayListId);
                return new NotFound($"Playlist {request.PlayListId} not found");
            }

            if (!PlayListAccess.IsOwner(playList, request.UserId))
            {
                logger.LogWarning(
                    "User {UserId} unauthorized to invite co-authors to playlist {PlayListId}",
                    request.UserId,
                    request.PlayListId);
                return new Forbidden($"User {request.UserId} is not the owner of playlist {request.PlayListId}");
            }

            if (request.CoAuthorUserId == playList.UserId)
            {
                logger.LogInformation(
                    "User {UserId} tried to invite the owner of playlist {PlayListId}",
                    request.CoAuthorUserId,
                    request.PlayListId);
                return new ValidationFailed(
                    $"User {request.CoAuthorUserId} already owns playlist {request.PlayListId}");
            }

            var invitee = await database.Users
                .SingleOrDefaultAsync(user => user.Id == request.CoAuthorUserId, cancellationToken);
            if (invitee == null)
            {
                logger.LogInformation("User {UserId} not found", request.CoAuthorUserId);
                return new NotFound($"User {request.CoAuthorUserId} not found");
            }

            var existingUserIds = await database.PlayListCoAuthors
                .AsNoTracking()
                .Where(coAuthor => coAuthor.PlayListId == request.PlayListId)
                .Select(coAuthor => coAuthor.UserId)
                .ToListAsync(cancellationToken);
            if (existingUserIds.Contains(request.CoAuthorUserId))
            {
                logger.LogInformation(
                    "User {UserId} is already invited to playlist {PlayListId}",
                    request.CoAuthorUserId,
                    request.PlayListId);
                return new Conflict(
                    $"User {request.CoAuthorUserId} is already a co-author or invitee of playlist {request.PlayListId}");
            }

            if (existingUserIds.Count >= coAuthorConfiguration.MaximumPerResource)
            {
                logger.LogInformation("Playlist {PlayListId} reached the co-author limit", request.PlayListId);
                return new Conflict(
                    $"Playlist {request.PlayListId} reached the limit of {coAuthorConfiguration.MaximumPerResource} co-authors");
            }

            var coAuthor = new PlayListCoAuthor
            {
                PlayListId = playList.Id,
                UserId = invitee.Id,
                User = invitee,
                InvitedByUserId = request.UserId,
                Status = CoAuthorStatus.Pending,
                InvitedAt = timeProvider.GetUtcNow().UtcDateTime
            };
            database.PlayListCoAuthors.Add(coAuthor);
            notificationPublisher.Publish(
                invitee.Id,
                NotificationType.CoAuthorInvitationReceived,
                request.UserId,
                NotificationResourceKind.PlayList,
                playList.Id,
                playList.Name);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (database.IsUniqueConstraintViolation(exception))
            {
                logger.LogInformation(
                    exception,
                    "User {UserId} was invited to playlist {PlayListId} concurrently",
                    request.CoAuthorUserId,
                    request.PlayListId);
                return new Conflict(
                    $"User {request.CoAuthorUserId} is already a co-author or invitee of playlist {request.PlayListId}");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to invite user {UserId} to playlist {PlayListId}",
                    request.CoAuthorUserId,
                    request.PlayListId);
                return new Failure(
                    $"Failed to invite user {request.CoAuthorUserId} to playlist {request.PlayListId}");
            }

            logger.LogInformation(
                "Invited user {UserId} to playlist {PlayListId}",
                request.CoAuthorUserId,
                request.PlayListId);
            return CoAuthorMemberApplicationResponse.FromEntity(coAuthor);
        }
    }
}
