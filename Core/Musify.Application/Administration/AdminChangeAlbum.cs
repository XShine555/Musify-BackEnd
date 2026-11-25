using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Albums.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminChangeAlbumResult(
        AdminAlbumApplicationResponse,
        NotFound,
        ValidationFailed,
        Failure);

    public record AdminChangeAlbumCommand(
        long ActorUserId,
        Guid AlbumId,
        string Title,
        string? Description,
        int? ReleaseYear,
        IReadOnlyList<Guid> TrackIds,
        string Reason)
        : ICommand<AdminChangeAlbumResult>;

    public class AdminChangeAlbumCommandHandler(
        IDatabase database,
        AdminActivityRecorder activityRecorder,
        TimeProvider timeProvider,
        ILogger<AdminChangeAlbumCommandHandler> logger)
        : ICommandHandler<AdminChangeAlbumCommand, AdminChangeAlbumResult>
    {
        public async ValueTask<AdminChangeAlbumResult> Handle(
            AdminChangeAlbumCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var album = await database.Albums
                .Include(item => item.Owner)
                .SingleOrDefaultAsync(item => item.Id == request.AlbumId, cancellationToken);
            if (album == null)
            {
                logger.LogInformation("Album {AlbumId} not found", request.AlbumId);
                return new NotFound($"Album {request.AlbumId} not found");
            }

            AlbumChangeService.ApplyDetails(album, request.Title, request.Description, request.ReleaseYear);

            var tracksError = await AlbumChangeService.ReplaceTracksAsync(
                database,
                timeProvider,
                album,
                request.TrackIds,
                cancellationToken);
            if (tracksError != null)
                return tracksError;

            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.Album,
                album.Id,
                album.Title,
                AdminChange.Updated,
                request.Reason);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change album {AlbumId} as administrator", album.Id);
                return new Failure($"Failed to change album {album.Id}");
            }

            logger.LogInformation(
                "Administrator {ActorUserId} changed album {AlbumId}",
                request.ActorUserId,
                album.Id);

            return AdminAlbumApplicationResponse.FromEntity(album, album.Owner.Name, request.TrackIds.Count);
        }
    }
}
