using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Albums
{
    public union RemoveTrackFromAlbumResult(Success, NotFound, Forbidden, Conflict, Failure);

    public record RemoveTrackFromAlbumCommand(long UserId, Guid AlbumId, Guid TrackId)
        : ICommand<RemoveTrackFromAlbumResult>;

    public class RemoveTrackFromAlbumCommandHandler(
        IDatabase database,
        ILogger<RemoveTrackFromAlbumCommandHandler> logger)
        : ICommandHandler<RemoveTrackFromAlbumCommand, RemoveTrackFromAlbumResult>
    {
        public async ValueTask<RemoveTrackFromAlbumResult> Handle(RemoveTrackFromAlbumCommand request, CancellationToken cancellationToken)
        {
            var album = await database.Albums
                .AsNoTracking()
                .SingleOrDefaultAsync(a => a.Id == request.AlbumId, cancellationToken);
            if (album == null)
            {
                logger.LogInformation("Album {AlbumId} not found", request.AlbumId);
                return new NotFound($"Album {request.AlbumId} not found");
            }

            if (album.OwnerUserId != request.UserId)
            {
                logger.LogWarning("User {UserId} is not the owner of album {AlbumId}", request.UserId, request.AlbumId);
                return new Forbidden($"User {request.UserId} is not the owner of album {request.AlbumId}");
            }

            var albumTracks = await database.AlbumHasTracks
                .Where(albumTrack => albumTrack.AlbumId == request.AlbumId)
                .OrderBy(albumTrack => albumTrack.TrackNumber)
                .ToListAsync(cancellationToken);

            var link = albumTracks.SingleOrDefault(albumTrack => albumTrack.TrackId == request.TrackId);
            if (link == null)
            {
                logger.LogInformation("Track {TrackId} not in album {AlbumId}", request.TrackId, request.AlbumId);
                return new NotFound("Track is not in the album.");
            }

            database.AlbumHasTracks.Remove(link);

            var trackNumber = 1;
            foreach (var remaining in albumTracks.Where(albumTrack => albumTrack.Id != link.Id))
            {
                remaining.TrackNumber = trackNumber++;
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Album {AlbumId} was changed by another request", request.AlbumId);

                var isStillInAlbum = await database.AlbumHasTracks
                    .AnyAsync(albumTrack => albumTrack.Id == link.Id, cancellationToken);
                if (!isStillInAlbum)
                    return new NotFound("Track is not in the album.");

                return new Conflict($"Album {request.AlbumId} was changed by another request. Try again.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to remove track {TrackId} from album {AlbumId}",
                    request.TrackId,
                    request.AlbumId);
                return new Failure($"Failed to remove track {request.TrackId} from album {request.AlbumId}");
            }

            logger.LogInformation("Removed track {TrackId} from album {AlbumId}", request.TrackId, request.AlbumId);

            return new Success();
        }
    }
}
