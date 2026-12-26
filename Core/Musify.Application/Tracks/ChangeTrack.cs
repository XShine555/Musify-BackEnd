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
    public union ChangeTrackResult(TrackApplicationResponse, NotFound, Forbidden, Conflict, ValidationFailed, Failure);

    public record ChangeTrackCommand(
        long UserId,
        Guid TrackId,
        string Title,
        IReadOnlyCollection<Genre> Tags)
        : ICommand<ChangeTrackResult>;

    public class ChangeTrackCommandHandler(
        IDatabase database,
        TrackAccess trackAccess,
        ILogger<ChangeTrackCommandHandler> logger)
        : ICommandHandler<ChangeTrackCommand, ChangeTrackResult>
    {
        public async ValueTask<ChangeTrackResult> Handle(
            ChangeTrackCommand request,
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
                logger.LogWarning("User {UserId} unauthorized to change track {TrackId}", request.UserId, request.TrackId);
                return new Forbidden($"User {request.UserId} is not an owner or co-author of track {request.TrackId}");
            }

            if (track.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Track {TrackId} is being removed and cannot be changed", request.TrackId);
                return new Conflict($"Track {request.TrackId} is being removed");
            }

            var validationError = TrackChangeService.Validate(request.Title, request.Tags);
            if (validationError != null)
                return validationError;

            await TrackChangeService.ApplyAsync(database, track, request.Title, request.Tags, cancellationToken);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException
                || database.IsUniqueConstraintViolation(exception))
            {
                logger.LogInformation("Track {TrackId} was changed by another request", request.TrackId);
                return new Conflict($"Track {request.TrackId} was changed by another request. Try again.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change track {TrackId}", track.Id);
                return new Failure($"Failed to change track {track.Id}");
            }

            return await TrackResponseLoader.LoadAsync(database, track, request.UserId, cancellationToken);
        }
    }
}
