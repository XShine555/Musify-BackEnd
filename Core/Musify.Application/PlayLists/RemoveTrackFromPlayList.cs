using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union RemoveTrackFromPlayListResult(Success, NotFound, Forbidden, Conflict, Failure);

    public record RemoveTrackFromPlayListCommand(long UserId, Guid PlayListId, Guid TrackId)
        : ICommand<RemoveTrackFromPlayListResult>;

    public class RemoveTrackFromPlayListCommandHandler(
        IDatabase database,
        PlayListAccess playListAccess,
        ILogger<RemoveTrackFromPlayListCommandHandler> logger)
        : ICommandHandler<RemoveTrackFromPlayListCommand, RemoveTrackFromPlayListResult>
    {
        public async ValueTask<RemoveTrackFromPlayListResult> Handle(RemoveTrackFromPlayListCommand request, CancellationToken cancellationToken)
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

            var link = await database.PlayListHasTracks
                .SingleOrDefaultAsync(plt => plt.PlayListId == request.PlayListId && plt.TrackId == request.TrackId, cancellationToken);
            if (link == null)
            {
                logger.LogInformation("Track {TrackId} not in playlist {PlayListId}", request.TrackId, request.PlayListId);
                return new NotFound("Track is not in the playlist.");
            }

            database.PlayListHasTracks.Remove(link);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Track {TrackId} was removed from playlist {PlayListId} by another request", request.TrackId, request.PlayListId);
                return new NotFound("Track is not in the playlist.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to remove track {TrackId} from playlist {PlayListId}",
                    request.TrackId,
                    request.PlayListId);
                return new Failure($"Failed to remove track {request.TrackId} from playlist {request.PlayListId}");
            }

            logger.LogInformation("Removed track {TrackId} from playlist {PlayListId}", request.TrackId, request.PlayListId);

            return new Success();
        }
    }
}
