using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public union GetAlbumCoverResult(CoverLocation, NotFound, ValidationFailed);

    public record GetAlbumCoverQuery(Guid AlbumId, PictureSize Size)
        : IQuery<GetAlbumCoverResult>;

    public class GetAlbumCoverQueryHandler(
        IDatabase database,
        CoverLocator coverLocator,
        AlbumConfiguration albumConfiguration)
        : IQueryHandler<GetAlbumCoverQuery, GetAlbumCoverResult>
    {
        public async ValueTask<GetAlbumCoverResult> Handle(GetAlbumCoverQuery request, CancellationToken cancellationToken)
        {
            if (!Enum.IsDefined(request.Size))
                return new ValidationFailed("Unsupported picture size.");

            var pictures = await database.Albums.AsNoTracking()
                .Where(a => a.Id == request.AlbumId)
                .Select(a => a.Pictures)
                .SingleOrDefaultAsync(cancellationToken);

            if (pictures == null)
                return new NotFound($"Cover for album {request.AlbumId} not found");

            var location = coverLocator.Find(
                albumConfiguration.Routes,
                new CoverNames(pictures.SmallName, pictures.MediumName, pictures.LargeName),
                request.Size,
                isPublic: true);
            if (location == null)
                return new NotFound($"Cover picture for album {request.AlbumId} not found");

            return location;
        }
    }
}
