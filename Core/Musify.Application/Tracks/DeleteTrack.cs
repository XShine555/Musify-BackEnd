using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union DeleteTrackResult(Success, NotFound, Forbidden, Conflict, Failure);

    public record DeleteTrackCommand(
        long UserId,
        Guid TrackId)
        : ICommand<DeleteTrackResult>;

    public class DeleteTrackCommandHandler(
        IDatabase database,
        IEventBus eventBus,
        ILogger<DeleteTrackCommandHandler> logger)
        : ICommandHandler<DeleteTrackCommand, DeleteTrackResult>
    {
        public async ValueTask<DeleteTrackResult> Handle(DeleteTrackCommand request, CancellationToken cancellationToken)
        {
            var track = await database.Tracks.SingleOrDefaultAsync(t => t.Id == request.TrackId, cancellationToken);
            if (track == null)
            {
                logger.LogInformation("Track {TrackId} not found", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }

            if (!TrackAccess.IsOwner(track, request.UserId))
            {
                logger.LogWarning("User {UserId} unauthorized to delete track {TrackId}", request.UserId, request.TrackId);
                return new Forbidden($"User {request.UserId} is not the owner of track {request.TrackId}");
            }

            if (track.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Track {TrackId} is already being removed", request.TrackId);
                return new Conflict("Track is already being removed");
            }

            if (track.Audio.IsInProgress)
            {
                logger.LogWarning("Track {TrackId} is currently being processed and cannot be deleted", request.TrackId);
                return new Conflict("Track is currently being processed and cannot be deleted");
            }

            track.LifeCycleStatus = LifeCycleStatus.Removing;

            try
            {
                await eventBus.PublishAsync(
                    new DeleteTrackEvent(track.Id, request.UserId),
                    cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish delete track event for track {TrackId}", request.TrackId);
                return new Failure($"Failed to delete track {request.TrackId}");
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
                logger.LogError(exception, "Failed to mark track {TrackId} as processing before deletion", request.TrackId);
                return new Failure($"Failed to delete track {request.TrackId}");
            }

            return new Success();
        }
    }
}
