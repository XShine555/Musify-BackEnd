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
    public union AdminChangeAlbumImageResult(Success, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminChangeAlbumImageCommand(long ActorUserId, Guid AlbumId, Guid ImageIntentId, string Reason)
        : ICommand<AdminChangeAlbumImageResult>;

    public class AdminChangeAlbumImageCommandHandler(
        IDatabase database,
        AlbumPictureService pictureService,
        AdminActivityRecorder activityRecorder,
        ILogger<AdminChangeAlbumImageCommandHandler> logger)
        : ICommandHandler<AdminChangeAlbumImageCommand, AdminChangeAlbumImageResult>
    {
        public async ValueTask<AdminChangeAlbumImageResult> Handle(
            AdminChangeAlbumImageCommand request,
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
                AdminChange.Updated,
                request.Reason);

            var change = await pictureService.ChangeAsync(
                album,
                request.ActorUserId,
                request.ImageIntentId,
                cancellationToken);
            return change switch
            {
                Success success => success,
                NotFound error => error,
                Conflict error => error,
                ValidationFailed error => error,
                Failure error => error,
            };
        }
    }
}
