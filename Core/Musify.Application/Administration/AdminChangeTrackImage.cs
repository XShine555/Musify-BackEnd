using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminChangeTrackImageResult(Success, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminChangeTrackImageCommand(long ActorUserId, Guid TrackId, Guid ImageIntentId, string Reason)
        : ICommand<AdminChangeTrackImageResult>;

    public class AdminChangeTrackImageCommandHandler(
        IDatabase database,
        TrackPictureService pictureService,
        AdminActivityRecorder activityRecorder,
        ILogger<AdminChangeTrackImageCommandHandler> logger)
        : ICommandHandler<AdminChangeTrackImageCommand, AdminChangeTrackImageResult>
    {
        public async ValueTask<AdminChangeTrackImageResult> Handle(
            AdminChangeTrackImageCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var track = await database.Tracks
                .SingleOrDefaultAsync(item => item.Id == request.TrackId, cancellationToken);
            if (track == null)
            {
                logger.LogInformation("Track {TrackId} not found", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }

            if (track.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Track {TrackId} is being removed and cannot be changed", request.TrackId);
                return new Conflict($"Track {request.TrackId} is being removed");
            }

            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.Track,
                track.Id,
                track.Title,
                AdminChange.Updated,
                request.Reason);

            var change = await pictureService.ChangeAsync(
                track,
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
