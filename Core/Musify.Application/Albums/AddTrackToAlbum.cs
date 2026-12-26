using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public union AddTrackToAlbumResult(Success, NotFound, Forbidden, Conflict, Failure);

    public record AddTrackToAlbumCommand(long UserId, Guid AlbumId, Guid TrackId)
        : ICommand<AddTrackToAlbumResult>;

    public class AddTrackToAlbumCommandHandler(
        IDatabase database,
        ILogger<AddTrackToAlbumCommandHandler> logger,
        TimeProvider timeProvider)
        : ICommandHandler<AddTrackToAlbumCommand, AddTrackToAlbumResult>
    {
        public async ValueTask<AddTrackToAlbumResult> Handle(AddTrackToAlbumCommand request, CancellationToken cancellationToken)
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

            var track = await database.Tracks
                .AsNoTracking()
                .SingleOrDefaultAsync(t => t.Id == request.TrackId, cancellationToken);
            if (track == null || track.LifeCycleStatus != LifeCycleStatus.Active)
            {
                logger.LogInformation("Track {TrackId} not found or not active", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }

            if (track.OwnerUserId != request.UserId)
            {
                logger.LogWarning("User {UserId} does not own track {TrackId}", request.UserId, request.TrackId);
                return new Forbidden($"User {request.UserId} does not own track {request.TrackId}");
            }

            var alreadyAdded = await database.AlbumHasTracks
                .AsNoTracking()
                .AnyAsync(albumTrack => albumTrack.AlbumId == request.AlbumId && albumTrack.TrackId == request.TrackId, cancellationToken);
            if (alreadyAdded)
            {
                logger.LogInformation("Track {TrackId} already in album {AlbumId}", request.TrackId, request.AlbumId);
                return new Conflict("Track is already in the album.");
            }

            var albumTracksQuery = database.AlbumHasTracks
                .Where(albumTrack => albumTrack.AlbumId == request.AlbumId);

            var hasTracks = await albumTracksQuery.AnyAsync(cancellationToken);
            var nextTrackNumber = hasTracks
                ? await albumTracksQuery.MaxAsync(albumTrack => albumTrack.TrackNumber, cancellationToken) + 1
                : 1;

            var link = new AlbumHasTrack
            {
                AddedAt = timeProvider.GetUtcNow().UtcDateTime,
                AlbumId = request.AlbumId,
                TrackId = request.TrackId,
                TrackNumber = nextTrackNumber
            };

            await database.AlbumHasTracks.AddAsync(link, cancellationToken);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (database.IsUniqueConstraintViolation(exception))
            {
                database.AlbumHasTracks.Entry(link).State = EntityState.Detached;
                logger.LogInformation("Track {TrackId} was added to album {AlbumId} by another request", request.TrackId, request.AlbumId);
                return new Conflict("Track is already in the album.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to add track {TrackId} to album {AlbumId}", request.TrackId, request.AlbumId);
                return new Failure($"Failed to add track {request.TrackId} to album {request.AlbumId}");
            }

            logger.LogInformation("Added track {TrackId} to album {AlbumId} as number {TrackNumber}",
                request.TrackId, request.AlbumId, nextTrackNumber);

            return new Success();
        }
    }
}
