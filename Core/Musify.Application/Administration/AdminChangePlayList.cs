using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminChangePlayListResult(
        AdminPlayListApplicationResponse,
        NotFound,
        Conflict,
        ValidationFailed,
        Failure);

    public record AdminChangePlayListCommand(
        long ActorUserId,
        Guid PlayListId,
        long OwnerUserId,
        string Name,
        string? Description,
        PlaylistVisibility Visibility,
        IReadOnlyList<Guid> TrackIds,
        string Reason)
        : ICommand<AdminChangePlayListResult>;

    public class AdminChangePlayListCommandHandler(
        IDatabase database,
        AdminActivityRecorder activityRecorder,
        TimeProvider timeProvider,
        ILogger<AdminChangePlayListCommandHandler> logger)
        : ICommandHandler<AdminChangePlayListCommand, AdminChangePlayListResult>
    {
        public async ValueTask<AdminChangePlayListResult> Handle(
            AdminChangePlayListCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var playList = await database.PlayLists
                .Include(item => item.CoAuthors)
                .ThenInclude(coAuthor => coAuthor.User)
                .SingleOrDefaultAsync(item => item.Id == request.PlayListId, cancellationToken);
            if (playList == null)
            {
                logger.LogInformation("Playlist {PlayListId} not found", request.PlayListId);
                return new NotFound($"Playlist {request.PlayListId} not found");
            }

            if (playList.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Playlist {PlayListId} is being removed and cannot be changed", request.PlayListId);
                return new Conflict($"Playlist {request.PlayListId} is being removed");
            }

            var owner = await database.Users
                .AsNoTracking()
                .SingleOrDefaultAsync(user => user.Id == request.OwnerUserId, cancellationToken);
            if (owner == null)
            {
                logger.LogInformation("User {UserId} not found", request.OwnerUserId);
                return new NotFound($"User {request.OwnerUserId} not found");
            }

            var ownerChanged = playList.UserId != owner.Id;
            playList.UserId = owner.Id;
            var transferredCoAuthors = playList.CoAuthors
                .Where(coAuthor => coAuthor.UserId == owner.Id)
                .ToList();
            database.PlayListCoAuthors.RemoveRange(transferredCoAuthors);
            PlayListChangeService.ApplyDetails(playList, request.Name, request.Description, request.Visibility);

            var tracksError = await PlayListChangeService.ReplaceTracksAsync(
                database,
                timeProvider,
                playList,
                request.TrackIds,
                cancellationToken);
            if (tracksError != null)
                return tracksError;

            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.PlayList,
                playList.Id,
                playList.Name,
                AdminChange.Updated,
                request.Reason);
            if (ownerChanged)
            {
                activityRecorder.Record(
                    request.ActorUserId,
                    AdminResourceKind.PlayList,
                    playList.Id,
                    playList.Name,
                    AdminChange.OwnerTransferred,
                    request.Reason);
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException
                || database.IsUniqueConstraintViolation(exception))
            {
                logger.LogInformation("Playlist {PlayListId} was changed by another request", request.PlayListId);
                return new Conflict($"Playlist {request.PlayListId} was changed by another request. Try again.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change playlist {PlayListId} as administrator", playList.Id);
                return new Failure($"Failed to change playlist {playList.Id}");
            }

            logger.LogInformation(
                "Administrator {ActorUserId} changed playlist {PlayListId}",
                request.ActorUserId,
                playList.Id);

            return AdminPlayListApplicationResponse.FromEntity(playList, owner.Name, request.TrackIds.Count);
        }
    }
}
