using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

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
                    TrackCount = a.AlbumTracks.Count,
                    CoverTrackIds = a.AlbumTracks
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
