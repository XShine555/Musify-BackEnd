using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union GetTrackCoverResult(TrackCoverLocation, NotFound, ValidationFailed) : IAppResult<TrackCoverLocation>;

    public record GetTrackCoverQuery(Guid TrackId, PictureSize Size)
        : IQuery<GetTrackCoverResult>;

    public class GetTrackCoverQueryHandler(
        IDatabase database,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration)
        : IQueryHandler<GetTrackCoverQuery, GetTrackCoverResult>
    {
        public async ValueTask<GetTrackCoverResult> Handle(GetTrackCoverQuery request, CancellationToken cancellationToken)
        {
            if (!Enum.IsDefined(request.Size))
                return new ValidationFailed("Unsupported picture size.");

            var track = await database.Tracks.AsNoTracking()
                .Where(t => t.Id == request.TrackId)
                .Select(t => new { t.Pictures.SmallName, t.Pictures.MediumName, t.Pictures.LargeName })
                .SingleOrDefaultAsync(cancellationToken);

            if (track == null)
                return new NotFound($"Track {request.TrackId} not found");

            var routes = trackConfiguration.Routes;
            var (name, key) = request.Size switch
            {
                PictureSize.Small => (track.SmallName, BuildKey(routes.BuildSmallPicturePath, track.SmallName)),
                PictureSize.Medium => (track.MediumName, BuildKey(routes.BuildMediumPicturePath, track.MediumName)),
                PictureSize.Large => (track.LargeName, BuildKey(routes.BuildLargePicturePath, track.LargeName)),
                _ => throw new ArgumentOutOfRangeException(nameof(request), request.Size, "Unsupported picture size.")
            };

            if (string.IsNullOrEmpty(name) || key == null)
                return new NotFound($"Cover picture for track {request.TrackId} not found");

            var contentType = name.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
                ? "image/webp"
                : name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                    ? "image/png"
                    : "image/jpeg";

            return new TrackCoverLocation(storageConfiguration.Bucket, key, contentType);
        }

        static string? BuildKey(Func<string, string> builder, string? name)
            => string.IsNullOrEmpty(name) ? null : builder(name);
    }
}
