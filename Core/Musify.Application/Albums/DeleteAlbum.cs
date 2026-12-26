using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Albums.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Albums
{
    public union DeleteAlbumResult(Success, NotFound, Forbidden, Failure);

    public record DeleteAlbumCommand(long UserId, Guid AlbumId)
        : ICommand<DeleteAlbumResult>;

    public class DeleteAlbumCommandHandler(
        IDatabase database,
        IEventBus eventBus,
        ILogger<DeleteAlbumCommandHandler> logger)
        : ICommandHandler<DeleteAlbumCommand, DeleteAlbumResult>
    {
        public async ValueTask<DeleteAlbumResult> Handle(DeleteAlbumCommand request, CancellationToken cancellationToken)
        {
            var album = await database.Albums
                .SingleOrDefaultAsync(a => a.Id == request.AlbumId, cancellationToken);
            if (album == null)
            {
                logger.LogDebug("Album {AlbumId} not found", request.AlbumId);
                return new NotFound($"Album {request.AlbumId} not found");
            }

            if (album.OwnerUserId != request.UserId)
            {
                logger.LogWarning("Album {AlbumId} does not belong to user {UserId}", request.AlbumId, request.UserId);
                return new Forbidden($"Album {request.AlbumId} does not belong to user {request.UserId}");
            }

            try
            {
                await AlbumDeletionService.DeleteAsync(database, eventBus, album, cancellationToken);
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Album {AlbumId} was deleted by another request", request.AlbumId);
                return new NotFound($"Album {request.AlbumId} not found");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to delete album {AlbumId}", request.AlbumId);
                return new Failure($"Failed to delete album {request.AlbumId}");
            }

            logger.LogInformation("Deleted album {AlbumId} for user {UserId}", request.AlbumId, request.UserId);

            return new Success();
        }
    }
}
