using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminChangeTrackResult(AdminTrackApplicationResponse, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminChangeTrackCommand(
        long ActorUserId,
        Guid TrackId,
        string Title,
        IReadOnlyCollection<Genre> Tags,
        string Reason)
        : ICommand<AdminChangeTrackResult>;

    public class AdminChangeTrackCommandHandler(
        IDatabase database,
        AdminActivityRecorder activityRecorder,
        ILogger<AdminChangeTrackCommandHandler> logger)
        : ICommandHandler<AdminChangeTrackCommand, AdminChangeTrackResult>
    {
        public async ValueTask<AdminChangeTrackResult> Handle(
            AdminChangeTrackCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var trackError = TrackChangeService.Validate(request.Title, request.Tags);
            if (trackError != null)
                return trackError;

            var track = await database.Tracks
                .Include(item => item.Owner)
                .Include(item => item.Tags)
                .IncludeAcceptedCoAuthors()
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

            await TrackChangeService.ApplyAsync(database, track, request.Title, request.Tags, cancellationToken);
            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.Track,
                track.Id,
                track.Title,
                AdminChange.Updated,
                request.Reason);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change track {TrackId} as administrator", track.Id);
                return new Failure($"Failed to change track {track.Id}");
            }

            logger.LogInformation(
                "Administrator {ActorUserId} changed track {TrackId}",
                request.ActorUserId,
                track.Id);

            return AdminTrackApplicationResponse.FromEntity(track);
        }
    }
}
