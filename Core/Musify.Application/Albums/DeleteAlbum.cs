using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Albums
{
    public union DeleteAlbumResult(Success, NotFound, Forbidden, Failure) : IAppResult<Success>;

    public record DeleteAlbumCommand(long UserId, Guid AlbumId)
        : ICommand<DeleteAlbumResult>;

    public class DeleteAlbumCommandHandler(
        IDatabase database,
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

            database.Albums.Remove(album);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to delete album {AlbumId}", request.AlbumId);
                return new Failure($"Failed to delete album {request.AlbumId}");
            }

            logger.LogInformation("Deleted album {AlbumId} for user {UserId}", request.AlbumId, request.UserId);

            return new Success();
        }
    }
}
