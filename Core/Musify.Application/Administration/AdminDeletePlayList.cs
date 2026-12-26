using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminDeletePlayListResult(Success, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminDeletePlayListCommand(long ActorUserId, Guid PlayListId, string Reason)
        : ICommand<AdminDeletePlayListResult>;

    public class AdminDeletePlayListCommandHandler(
        IDatabase database,
        IEventBus eventBus,
        AdminActivityRecorder activityRecorder,
        ILogger<AdminDeletePlayListCommandHandler> logger)
        : ICommandHandler<AdminDeletePlayListCommand, AdminDeletePlayListResult>
    {
        public async ValueTask<AdminDeletePlayListResult> Handle(
            AdminDeletePlayListCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var playList = await database.PlayLists
                .SingleOrDefaultAsync(item => item.Id == request.PlayListId, cancellationToken);
            if (playList == null)
            {
                logger.LogInformation("Playlist {PlayListId} not found", request.PlayListId);
                return new NotFound($"Playlist {request.PlayListId} not found");
            }

            if (playList.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Playlist {PlayListId} is already being removed", request.PlayListId);
                return new Conflict($"Playlist {request.PlayListId} is already being removed");
            }

            playList.LifeCycleStatus = LifeCycleStatus.Removing;
            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.PlayList,
                playList.Id,
                playList.Name,
                AdminChange.Deleted,
                request.Reason);

            try
            {
                await eventBus.PublishAsync(new DeletePlayListEvent(playList.Id, playList.UserId), cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish delete playlist event for playlist {PlayListId}", playList.Id);
                return new Failure($"Failed to delete playlist {playList.Id}");
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Playlist {PlayListId} was deleted by another request", request.PlayListId);
                return new NotFound($"Playlist {request.PlayListId} not found");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to mark playlist {PlayListId} as removing", playList.Id);
                return new Failure($"Failed to delete playlist {playList.Id}");
            }

            logger.LogInformation(
                "Administrator {ActorUserId} requested deletion of playlist {PlayListId}",
                request.ActorUserId,
                playList.Id);

            return new Success();
        }
    }
}
