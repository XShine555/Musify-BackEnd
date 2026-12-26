using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public union GetAlbumByIdResult(AlbumApplicationResponse, NotFound);

    public record GetAlbumByIdQuery(Guid Id)
        : IQuery<GetAlbumByIdResult>;

    public class GetAlbumByIdQueryHandler(IDatabase database)
        : IQueryHandler<GetAlbumByIdQuery, GetAlbumByIdResult>
    {
        public async ValueTask<GetAlbumByIdResult> Handle(GetAlbumByIdQuery request, CancellationToken cancellationToken)
        {
            var album = await database.Albums
                .AsNoTracking()
                .Where(a => a.Id == request.Id)
                .Select(a => new
                {
                    Album = a,
                    OwnerName = a.Owner.Name,
                    TrackCount = a.AlbumTracks.Count(albumTrack =>
                        albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active),
                    CoverTrackIds = a.AlbumTracks
                        .Where(albumTrack => albumTrack.Track.LifeCycleStatus == LifeCycleStatus.Active)
                        .OrderBy(albumTrack => albumTrack.TrackNumber)
                        .Take(AlbumApplicationResponse.CoverTrackCount)
                        .Select(albumTrack => albumTrack.TrackId)
                        .ToList()
                })
                .SingleOrDefaultAsync(cancellationToken);

            if (album == null)
                return new NotFound($"Album {request.Id} not found");

            return AlbumApplicationResponse.FromEntity(
                album.Album,
                album.OwnerName,
                album.TrackCount,
                album.CoverTrackIds);
        }
    }
}
