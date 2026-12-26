using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union ChangePlayListResult(PlayListApplicationResponse, NotFound, Forbidden, Conflict, Failure);

    public record ChangePlayListCommand(
        long UserId,
        Guid PlayListId,
        string Name,
        string? Description,
        PlaylistVisibility Visibility)
        : ICommand<ChangePlayListResult>;

    public class ChangePlayListCommandHandler(
        IDatabase database,
        PlayListAccess playListAccess,
        ILogger<ChangePlayListCommandHandler> logger)
        : ICommandHandler<ChangePlayListCommand, ChangePlayListResult>
    {
        public async ValueTask<ChangePlayListResult> Handle(ChangePlayListCommand request, CancellationToken cancellationToken)
        {
            var playListEntity = await database.PlayLists.SingleOrDefaultAsync(pl => pl.Id == request.PlayListId, cancellationToken);
            if (playListEntity == null)
            {
                logger.LogInformation("Playlist {PlayListId} not found", request.PlayListId);
                return new NotFound($"Playlist {request.PlayListId} not found");
            }

            if (!await playListAccess.CanEditAsync(playListEntity, request.UserId, cancellationToken))
            {
                logger.LogWarning("User {UserId} is not an owner or co-author of playlist {PlayListId}", request.UserId, request.PlayListId);
                return new Forbidden($"User {request.UserId} is not an owner or co-author of playlist {request.PlayListId}");
            }

            if (playListEntity.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Playlist {PlayListId} is being removed and cannot be changed", request.PlayListId);
                return new Conflict($"Playlist {request.PlayListId} is being removed");
            }

            var isVisibilityChange = request.Visibility != playListEntity.Visibility;
            if (isVisibilityChange && !PlayListAccess.IsOwner(playListEntity, request.UserId))
            {
                logger.LogWarning("User {UserId} cannot change the visibility of playlist {PlayListId}", request.UserId, request.PlayListId);
                return new Forbidden($"User {request.UserId} is not the owner of playlist {request.PlayListId} and cannot change its visibility");
            }

            PlayListChangeService.ApplyDetails(playListEntity, request.Name, request.Description, request.Visibility);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change playlist {PlayListId}", playListEntity.Id);
                return new Failure($"Failed to change playlist {playListEntity.Id}");
            }

            logger.LogInformation("Changed playlist {PlayListId}", playListEntity.Id);
            return await PlayListResponseLoader.LoadAsync(database, playListEntity, request.UserId, cancellationToken);
        }
    }
}
