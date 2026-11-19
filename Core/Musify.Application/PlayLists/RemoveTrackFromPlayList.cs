using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.PlayLists
{
    public union RemoveTrackFromPlayListResult(Success, NotFound, Forbidden) : IAppResult<Success>;

    public record RemoveTrackFromPlayListCommand(long UserId, Guid PlayListId, Guid TrackId)
        : ICommand<RemoveTrackFromPlayListResult>;

    public class RemoveTrackFromPlayListCommandHandler(
        IDatabase database,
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

            if (playList.UserId != request.UserId)
            {
                logger.LogWarning("User {UserId} is not the owner of playlist {PlayListId}", request.UserId, request.PlayListId);
                return new Forbidden($"User {request.UserId} is not the owner of playlist {request.PlayListId}");
            }

            var link = await database.PlayListHasTracks
                .SingleOrDefaultAsync(plt => plt.PlayListId == request.PlayListId && plt.TrackId == request.TrackId, cancellationToken);
            if (link == null)
            {
                logger.LogInformation("Track {TrackId} not in playlist {PlayListId}", request.TrackId, request.PlayListId);
                return new NotFound("Track is not in the playlist.");
            }

            database.PlayListHasTracks.Remove(link);
            await database.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Removed track {TrackId} from playlist {PlayListId}", request.TrackId, request.PlayListId);

            return new Success();
        }
    }
}
