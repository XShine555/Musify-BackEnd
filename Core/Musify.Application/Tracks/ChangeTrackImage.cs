using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union ChangeTrackImageResult(TrackApplicationResponse, NotFound, Forbidden, Failure, ValidationFailed, Conflict);

    public record ChangeTrackImageCommand(
        long UserId,
        Guid TrackId,
        Guid ImageIntentId)
        : ICommand<ChangeTrackImageResult>;

    public class ChangeTrackImageCommandHandler(
        IDatabase database,
        TrackAccess trackAccess,
        TrackPictureService pictureService,
        ILogger<ChangeTrackImageCommandHandler> logger)
        : ICommandHandler<ChangeTrackImageCommand, ChangeTrackImageResult>
    {
        public async ValueTask<ChangeTrackImageResult> Handle(
            ChangeTrackImageCommand request,
            CancellationToken cancellationToken)
        {
            var track = await database.Tracks
                .Include(item => item.Owner)
                .Include(item => item.Tags)
                .SingleOrDefaultAsync(item => item.Id == request.TrackId, cancellationToken);
            if (track == null)
            {
                logger.LogInformation("Track {TrackId} not found", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }

            if (!await trackAccess.CanEditAsync(track, request.UserId, cancellationToken))
            {
                logger.LogWarning("User {UserId} unauthorized to change picture of track {TrackId}", request.UserId, request.TrackId);
                return new Forbidden($"User {request.UserId} is not an owner or co-author of track {request.TrackId}");
            }

            if (track.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Track {TrackId} is being removed and cannot be changed", request.TrackId);
                return new Conflict($"Track {request.TrackId} is being removed");
            }

            var change = await pictureService.ChangeAsync(track, request.UserId, request.ImageIntentId, cancellationToken);
            return change switch
            {
                Success => await TrackResponseLoader.LoadAsync(database, track, request.UserId, cancellationToken),
                NotFound error => error,
                ValidationFailed error => error,
                Conflict error => error,
                Failure error => error,
            };
        }
    }
}
