using Mediator;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;

namespace Musify.Application.Tracks
{
    public union GetTrackByIdResult(TrackApplicationResponse, NotFound);

    public record GetTrackByIdQuery(Guid TrackId, long? RequestingUserId)
        : IQuery<GetTrackByIdResult>;

    public class GetTrackByIdQueryHandler(IDatabase database)
        : IQueryHandler<GetTrackByIdQuery, GetTrackByIdResult>
    {
        public async ValueTask<GetTrackByIdResult> Handle(GetTrackByIdQuery request, CancellationToken cancellationToken)
        {
            var track = await TrackResponseLoader.FindActiveAsync(
                database, request.TrackId, request.RequestingUserId, cancellationToken);
            if (track == null)
                return new NotFound($"Track {request.TrackId} not found");

            return track;
        }
    }
}
