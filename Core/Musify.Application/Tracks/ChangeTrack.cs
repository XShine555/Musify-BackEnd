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
    public union ChangeTrackResult(TrackApplicationResponse, NotFound, Forbidden, ValidationFailed, Failure);

    public record ChangeTrackCommand(
        long UserId,
        Guid TrackId,
        string Title,
        IReadOnlyCollection<Genre> Tags)
        : ICommand<ChangeTrackResult>;

    public class ChangeTrackCommandHandler(
        IDatabase database,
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

            if (track.OwnerUserId != request.UserId)
            {
                logger.LogWarning("User {UserId} unauthorized to change track {TrackId}", request.UserId, request.TrackId);
                return new Forbidden($"User {request.UserId} is not the owner of track {request.TrackId}");
            }

            var validationError = TrackChangeService.Validate(request.Title, request.Tags);
            if (validationError != null)
                return validationError;

            await TrackChangeService.ApplyAsync(database, track, request.Title, request.Tags, cancellationToken);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change track {TrackId}", track.Id);
                return new Failure($"Failed to change track {track.Id}");
            }

            return await TrackResponseLoader.LoadAsync(database, track, cancellationToken);
        }
    }
}
