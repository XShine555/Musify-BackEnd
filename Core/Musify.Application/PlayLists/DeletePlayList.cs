using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union DeletePlayListResult(Success, NotFound, Forbidden, Conflict, Failure);

    public record DeletePlayListCommand(long UserId, Guid PlayListId)
        : ICommand<DeletePlayListResult>;

    public class DeletePlayListCommandHandler(
        IDatabase database,
        IEventBus eventBus,
        ILogger<DeletePlayListCommandHandler> logger)
        : ICommandHandler<DeletePlayListCommand, DeletePlayListResult>
    {
        public async ValueTask<DeletePlayListResult> Handle(DeletePlayListCommand request, CancellationToken cancellationToken)
        {
            var playList = await database.PlayLists.SingleOrDefaultAsync(p => p.Id == request.PlayListId, cancellationToken);
            if (playList == null)
            {
                logger.LogDebug("Playlist {PlayListId} not found", request.PlayListId);
                return new NotFound($"Playlist {request.PlayListId} not found");
            }

            if (!PlayListAccess.IsOwner(playList, request.UserId))
            {
                logger.LogWarning("Playlist {PlayListId} does not belong to user {UserId}", request.PlayListId, request.UserId);
                return new Forbidden($"Playlist {request.PlayListId} does not belong to user {request.UserId}");
            }

            if (playList.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Playlist {PlayListId} is already being removed", request.PlayListId);
                return new Conflict($"Playlist {request.PlayListId} is already being removed");
            }

            playList.LifeCycleStatus = LifeCycleStatus.Removing;

            try
            {
                await eventBus.PublishAsync(
                    new DeletePlayListEvent(playList.Id, request.UserId),
                    cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish delete playlist event for playlist {PlayListId}", request.PlayListId);
                return new Failure($"Failed to delete playlist {request.PlayListId}");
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
                logger.LogError(exception, "Failed to mark playlist {PlayListId} as removing", request.PlayListId);
                return new Failure($"Failed to delete playlist {request.PlayListId}");
            }

            return new Success();
        }
    }
}
