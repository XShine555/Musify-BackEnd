using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union AddTrackToPlayListResult(TrackApplicationResponse, NotFound, Forbidden, Conflict, Failure);

    public record AddTrackToPlayListCommand(long UserId, Guid PlayListId, Guid TrackId)
        : ICommand<AddTrackToPlayListResult>;

    public class AddTrackToPlayListCommandHandler(
        IDatabase database,
        PlayListAccess playListAccess,
        ILogger<AddTrackToPlayListCommandHandler> logger,
        TimeProvider timeProvider)
        : ICommandHandler<AddTrackToPlayListCommand, AddTrackToPlayListResult>
    {
        public async ValueTask<AddTrackToPlayListResult> Handle(AddTrackToPlayListCommand request, CancellationToken cancellationToken)
        {
            var playList = await database.PlayLists
                .SingleOrDefaultAsync(pl => pl.Id == request.PlayListId, cancellationToken);
            if (playList == null)
            {
                logger.LogInformation("Playlist {PlayListId} not found", request.PlayListId);
                return new NotFound($"Playlist {request.PlayListId} not found");
            }

            if (!await playListAccess.CanEditAsync(playList, request.UserId, cancellationToken))
            {
                logger.LogWarning("User {UserId} is not an owner or co-author of playlist {PlayListId}", request.UserId, request.PlayListId);
                return new Forbidden($"User {request.UserId} is not an owner or co-author of playlist {request.PlayListId}");
            }

            if (playList.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Playlist {PlayListId} is being removed and cannot be changed", request.PlayListId);
                return new Conflict($"Playlist {request.PlayListId} is being removed");
            }

            // The response is loaded before saving, so nothing can fail once the track is added.
            var track = await TrackResponseLoader.FindActiveAsync(
                database, request.TrackId, request.UserId, cancellationToken);
            if (track == null)
            {
                logger.LogInformation("Track {TrackId} not found", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }

            var alreadyAdded = await database.PlayListHasTracks
                .AsNoTracking()
                .AnyAsync(plt => plt.PlayListId == request.PlayListId && plt.TrackId == request.TrackId, cancellationToken);
            if (alreadyAdded)
            {
                logger.LogInformation("Track {TrackId} already in playlist {PlayListId}", request.TrackId, request.PlayListId);
                return new Conflict("Track is already in the playlist.");
            }

            var playListTracksQuery = database.PlayListHasTracks
                .Where(plt => plt.PlayListId == request.PlayListId);

            var hasTracks = await playListTracksQuery.AnyAsync(cancellationToken);
            var nextPosition = hasTracks
                ? await playListTracksQuery.MaxAsync(plt => plt.Position, cancellationToken) + 1
                : 0;

            var link = new PlayListHasTrack
            {
                AddedAt = timeProvider.GetUtcNow().UtcDateTime,
                PlayListId = request.PlayListId,
                TrackId = request.TrackId,
                Position = nextPosition
            };

            await database.PlayListHasTracks.AddAsync(link, cancellationToken);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (database.IsUniqueConstraintViolation(exception))
            {
                database.PlayListHasTracks.Entry(link).State = EntityState.Detached;
                logger.LogInformation("Track {TrackId} was added to playlist {PlayListId} by another request", request.TrackId, request.PlayListId);
                return new Conflict("Track is already in the playlist.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to add track {TrackId} to playlist {PlayListId}",
                    request.TrackId,
                    request.PlayListId);
                return new Failure($"Failed to add track {request.TrackId} to playlist {request.PlayListId}");
            }

            logger.LogInformation("Added track {TrackId} to playlist {PlayListId} at position {Position}",
                request.TrackId, request.PlayListId, nextPosition);

            return track;
        }
    }
}
