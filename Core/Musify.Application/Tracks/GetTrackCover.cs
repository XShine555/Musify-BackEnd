using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union GetTrackCoverResult(CoverLocation, NotFound, ValidationFailed);

    public record GetTrackCoverQuery(Guid TrackId, PictureSize Size)
        : IQuery<GetTrackCoverResult>;

    public class GetTrackCoverQueryHandler(
        IDatabase database,
        CoverLocator coverLocator,
        TrackConfiguration trackConfiguration)
        : IQueryHandler<GetTrackCoverQuery, GetTrackCoverResult>
    {
        public async ValueTask<GetTrackCoverResult> Handle(GetTrackCoverQuery request, CancellationToken cancellationToken)
        {
            if (!Enum.IsDefined(request.Size))
                return new ValidationFailed("Unsupported picture size.");

            var names = await database.Tracks.AsNoTracking()
                .Where(t => t.Id == request.TrackId)
                .Select(t => new CoverNames(t.Pictures.SmallName, t.Pictures.MediumName, t.Pictures.LargeName))
                .SingleOrDefaultAsync(cancellationToken);

            if (names == null)
                return new NotFound($"Track {request.TrackId} not found");

            var location = coverLocator.Find(
                trackConfiguration.Routes,
                names,
                request.Size,
                isPublic: true);
            if (location == null)
                return new NotFound($"Cover picture for track {request.TrackId} not found");

            return location;
        }
    }
}
