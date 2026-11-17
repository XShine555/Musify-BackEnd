using ErrorOr;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public record ChangePlayListCommand(
        long UserId,
        Guid PlayListId,
        string Name,
        string? Description,
        PlaylistVisibility Visibility)
        : ICommand<ErrorOr<PlayListApplicationResponse>>;

    public class ChangePlayListCommandHandler(
        IDatabase database,
        ILogger<ChangePlayListCommandHandler> logger)
        : ICommandHandler<ChangePlayListCommand, ErrorOr<PlayListApplicationResponse>>
    {
        public async ValueTask<ErrorOr<PlayListApplicationResponse>> Handle(ChangePlayListCommand request, CancellationToken cancellationToken)
        {
            var playListEntity = await database.PlayLists.SingleOrDefaultAsync(pl => pl.Id == request.PlayListId, cancellationToken);
            if (playListEntity == null)
            {
                logger.LogInformation("Playlist {PlayListId} not found", request.PlayListId);
                return Error.NotFound();
            }

            if (playListEntity.UserId != request.UserId)
            {
                logger.LogWarning("User {UserId} is not the owner of playlist {PlayListId}", request.UserId, request.PlayListId);
                return Error.Unauthorized();
            }

            var name = request.Name.Trim();

            playListEntity.Name = name;
            playListEntity.NormalizedName = name.ToUpperInvariant();
            playListEntity.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            playListEntity.Visibility = request.Visibility;

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change playlist {PlayListId}", playListEntity.Id);
                return Error.Failure(description: $"Failed to change playlist {playListEntity.Id}");
            }

            logger.LogInformation("Changed playlist {PlayListId}", playListEntity.Id);
            return await PlayListResponseLoader.LoadAsync(database, playListEntity, cancellationToken);
        }
    }
}
