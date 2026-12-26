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
    public union ChangePlayListImageResult(PlayListApplicationResponse, NotFound, Forbidden, Failure, ValidationFailed, Conflict);

    public record ChangePlayListImageCommand(
        long UserId,
        Guid PlayListId,
        Guid ImageIntentId)
        : ICommand<ChangePlayListImageResult>;

    public class ChangePlayListImageCommandHandler(
        IDatabase database,
        PlayListAccess playListAccess,
        PlayListPictureService pictureService,
        ILogger<ChangePlayListImageCommandHandler> logger)
        : ICommandHandler<ChangePlayListImageCommand, ChangePlayListImageResult>
    {
        public async ValueTask<ChangePlayListImageResult> Handle(ChangePlayListImageCommand request, CancellationToken cancellationToken)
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

            var change = await pictureService.ChangeAsync(playListEntity, request.UserId, request.ImageIntentId, cancellationToken);
            return change switch
            {
                Success => await PlayListResponseLoader.LoadAsync(
                    database,
                    playListEntity,
                    request.UserId,
                    cancellationToken),
                NotFound error => error,
                ValidationFailed error => error,
                Conflict error => error,
                Failure error => error,
            };
        }
    }
}
