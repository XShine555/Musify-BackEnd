using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminDeleteTrackResult(Success, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminDeleteTrackCommand(long ActorUserId, Guid TrackId, string Reason)
        : ICommand<AdminDeleteTrackResult>;

    public class AdminDeleteTrackCommandHandler(
        IDatabase database,
        IEventBus eventBus,
        AdminActivityRecorder activityRecorder,
        ILogger<AdminDeleteTrackCommandHandler> logger)
        : ICommandHandler<AdminDeleteTrackCommand, AdminDeleteTrackResult>
    {
        public async ValueTask<AdminDeleteTrackResult> Handle(
            AdminDeleteTrackCommand request,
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
                logger.LogInformation("Track {TrackId} is already being removed", request.TrackId);
                return new Conflict($"Track {request.TrackId} is already being removed");
            }

            if (track.Audio.IsInProgress)
            {
                logger.LogWarning("Track {TrackId} is being processed and cannot be deleted", request.TrackId);
                return new Conflict($"Track {request.TrackId} is being processed and cannot be deleted");
            }

            track.LifeCycleStatus = LifeCycleStatus.Removing;
            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.Track,
                track.Id,
                track.Title,
                AdminChange.Deleted,
                request.Reason);

            try
            {
                await eventBus.PublishAsync(new DeleteTrackEvent(track.Id, track.OwnerUserId), cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish delete track event for track {TrackId}", track.Id);
                return new Failure($"Failed to delete track {track.Id}");
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Track {TrackId} was deleted by another request", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to mark track {TrackId} as removing", track.Id);
                return new Failure($"Failed to delete track {track.Id}");
            }

            logger.LogInformation(
                "Administrator {ActorUserId} requested deletion of track {TrackId}",
                request.ActorUserId,
                track.Id);

            return new Success();
        }
    }
}
