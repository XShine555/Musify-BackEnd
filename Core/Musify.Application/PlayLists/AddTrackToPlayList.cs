using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union AddTrackToPlayListResult(Success, NotFound, Forbidden, Conflict, Failure);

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

            var trackExists = await database.Tracks
                .AsNoTracking()
                .AnyAsync(t => t.Id == request.TrackId && t.LifeCycleStatus == LifeCycleStatus.Active, cancellationToken);
            if (!trackExists)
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

            await database.PlayListHasTracks.AddAsync(new PlayListHasTrack
            {
                AddedAt = timeProvider.GetUtcNow().UtcDateTime,
                PlayListId = request.PlayListId,
                TrackId = request.TrackId,
                Position = nextPosition
            }, cancellationToken);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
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

            return new Success();
        }
    }
}
