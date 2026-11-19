using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union GetTrackByIdResult(TrackApplicationResponse, NotFound) : IAppResult<TrackApplicationResponse>;

    public record GetTrackByIdQuery(Guid TrackId)
        : IQuery<GetTrackByIdResult>;

    public class GetTrackByIdQueryHandler(IDatabase database)
        : IQueryHandler<GetTrackByIdQuery, GetTrackByIdResult>
    {
        public async ValueTask<GetTrackByIdResult> Handle(GetTrackByIdQuery request, CancellationToken cancellationToken)
        {
            var entity = await database.Tracks.AsNoTracking()
                .Include(t => t.Owner)
                .Include(t => t.Tags)
                .Where(t => t.Id == request.TrackId && t.LifeCycleStatus == LifeCycleStatus.Active)
                .Select(t => new { Track = t, ListensCount = t.ListeningHistories.Count(l => l.IsCounted) })
                .SingleOrDefaultAsync(cancellationToken);

            if (entity == null)
                return new NotFound($"Track {request.TrackId} not found");

            return TrackApplicationResponse.FromEntity(entity.Track, entity.ListensCount);
        }
    }
}
