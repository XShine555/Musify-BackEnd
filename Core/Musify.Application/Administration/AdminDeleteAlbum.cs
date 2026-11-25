using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Services;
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

            database.Albums.Remove(album);
            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.Album,
                album.Id,
                album.Title,
                AdminChange.Deleted,
                request.Reason);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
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
