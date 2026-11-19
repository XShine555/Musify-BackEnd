using Mediator;
using Microsoft.EntityFrameworkCore;
using MimeMapping;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public union GetAlbumCoverResult(AlbumCoverLocation, NotFound, ValidationFailed) : IAppResult<AlbumCoverLocation>;

    public record GetAlbumCoverQuery(Guid AlbumId, PictureSize Size)
        : IQuery<GetAlbumCoverResult>;

    public class GetAlbumCoverQueryHandler(
        IDatabase database,
        ApplicationStorageConfiguration storageConfiguration,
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

            var routes = albumConfiguration.Routes;
            var (name, key) = request.Size switch
            {
                PictureSize.Small => (pictures.SmallName, BuildKey(routes.BuildSmallPicturePath, pictures.SmallName)),
                PictureSize.Medium => (pictures.MediumName, BuildKey(routes.BuildMediumPicturePath, pictures.MediumName)),
                PictureSize.Large => (pictures.LargeName, BuildKey(routes.BuildLargePicturePath, pictures.LargeName)),
                _ => throw new ArgumentOutOfRangeException(nameof(request), request.Size, "Unsupported picture size.")
            };

            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(key))
                return new NotFound($"Cover picture for album {request.AlbumId} not found");

            var contentType = MimeUtility.GetMimeMapping(name);
            return new AlbumCoverLocation(storageConfiguration.Bucket, key, contentType);
        }

        static string? BuildKey(Func<string, string> builder, string? name)
            => string.IsNullOrEmpty(name) ? null : builder(name);
    }
}
