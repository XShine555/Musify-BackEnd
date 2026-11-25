using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration.Responses;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union GetAdminAlbumTracksResult(AdminCollectionTracksApplicationResponse, NotFound);

    public record GetAdminAlbumTracksQuery(Guid AlbumId)
        : IQuery<GetAdminAlbumTracksResult>;

    public class GetAdminAlbumTracksQueryHandler(IDatabase database)
        : IQueryHandler<GetAdminAlbumTracksQuery, GetAdminAlbumTracksResult>
    {
        public async ValueTask<GetAdminAlbumTracksResult> Handle(
            GetAdminAlbumTracksQuery request,
            CancellationToken cancellationToken)
        {
            var albumExists = await database.Albums
                .AsNoTracking()
                .AnyAsync(album => album.Id == request.AlbumId, cancellationToken);
            if (!albumExists)
                return new NotFound($"Album {request.AlbumId} not found");

            var tracks = await database.AlbumHasTracks
                .AsNoTracking()
                .Include(link => link.Track.Owner)
                .Where(link => link.AlbumId == request.AlbumId)
                .Where(link => link.Track.LifeCycleStatus == LifeCycleStatus.Active)
                .OrderBy(link => link.TrackNumber)
                .ThenBy(link => link.AddedAt)
                .ThenBy(link => link.Id)
                .Select(link => link.Track)
                .ToListAsync(cancellationToken);

            return new AdminCollectionTracksApplicationResponse(
                tracks.Select(AdminCollectionTrackApplicationResponse.FromEntity).ToList());
        }
    }
}
