using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Services;
using Musify.Application.Albums.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminDeleteAlbumResult(Success, NotFound, ValidationFailed, Failure);

    public record AdminDeleteAlbumCommand(long ActorUserId, Guid AlbumId, string Reason)
        : ICommand<AdminDeleteAlbumResult>;

    public class AdminDeleteAlbumCommandHandler(
        IDatabase database,
        IEventBus eventBus,
        AdminActivityRecorder activityRecorder,
        ILogger<AdminDeleteAlbumCommandHandler> logger)
        : ICommandHandler<AdminDeleteAlbumCommand, AdminDeleteAlbumResult>
    {
        public async ValueTask<AdminDeleteAlbumResult> Handle(
            AdminDeleteAlbumCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var album = await database.Albums
                .SingleOrDefaultAsync(item => item.Id == request.AlbumId, cancellationToken);
            if (album == null)
            {
                logger.LogInformation("Album {AlbumId} not found", request.AlbumId);
                return new NotFound($"Album {request.AlbumId} not found");
            }

            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.Album,
                album.Id,
                album.Title,
                AdminChange.Deleted,
                request.Reason);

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
                logger.LogError(exception, "Failed to delete album {AlbumId} as administrator", album.Id);
                return new Failure($"Failed to delete album {album.Id}");
            }

            logger.LogInformation(
                "Administrator {ActorUserId} deleted album {AlbumId}",
                request.ActorUserId,
                album.Id);

            return new Success();
        }
    }
}
