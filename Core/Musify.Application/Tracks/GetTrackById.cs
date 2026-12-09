using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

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
            var entity = await database.Tracks.AsNoTracking()
                .Include(t => t.Owner)
                .Include(t => t.Tags)
                .IncludeAlbums()
                .Include(t => t.CoAuthors.Where(c => c.Status == CoAuthorStatus.Accepted))
                .ThenInclude(c => c.User)
                .Where(t => t.Id == request.TrackId && t.LifeCycleStatus == LifeCycleStatus.Active)
                .Select(t => new { Track = t, ListensCount = t.ListeningHistories.Count(l => l.IsCounted) })
                .SingleOrDefaultAsync(cancellationToken);

            if (entity == null)
                return new NotFound($"Track {request.TrackId} not found");

            return TrackApplicationResponse.FromEntity(entity.Track, entity.ListensCount, request.RequestingUserId);
        }
    }
}
