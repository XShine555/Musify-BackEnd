using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Tracks
{
    public union GetTracksByUserIdResult(PaginatedResponse<TrackApplicationResponse>) : IAppResult<PaginatedResponse<TrackApplicationResponse>>;

    public record GetTracksByUserIdQuery(
        long UserId,
        string? Name,
        int PageNumber,
        int PageSize,
        long? RequestingUserId = null)
        : IQuery<GetTracksByUserIdResult>;

    public class GetTracksByUserIdQueryHandler(IDatabase database)
        : IQueryHandler<GetTracksByUserIdQuery, GetTracksByUserIdResult>
    {
        public async ValueTask<GetTracksByUserIdResult> Handle(GetTracksByUserIdQuery request, CancellationToken cancellationToken)
        {
            var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
            var pageSize = request.PageSize < 1 ? 10 : request.PageSize;

            var tracksQuery = database.UserHasTracks
                .AsNoTracking()
                .Include(ut => ut.Track.Owner)
                .Include(ut => ut.Track.Tags)
                .Where(p => p.UserId == request.UserId);

            if (request.RequestingUserId == request.UserId)
            {
                tracksQuery = tracksQuery.Where(p => p.Track.LifeCycleStatus != LifeCycleStatus.Removing);
            }
            else
            {
                tracksQuery = tracksQuery.Where(p => p.Track.LifeCycleStatus == LifeCycleStatus.Active);
            }

            if (!string.IsNullOrEmpty(request.Name))
            {
                var normalizedName = request.Name.Trim().ToUpperInvariant();
                tracksQuery = tracksQuery.Where(t => t.Track.NormalizedTitle.Contains(normalizedName));
            }

            var totalCount = await tracksQuery.CountAsync(cancellationToken);

            var pagedEntities = await tracksQuery
                .OrderBy(t => t.Track.CreatedAt)
                .Select(t => new { t.Track, ListensCount = t.Track.ListeningHistories.Count(l => l.IsCounted) })
                .ToPagedListAsync(pageNumber, pageSize, totalCount, cancellationToken);

            var pagedTracks = new StaticPagedList<TrackApplicationResponse>(
                pagedEntities.Select(x => TrackApplicationResponse.FromEntity(x.Track, x.ListensCount)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<TrackApplicationResponse>.FromPagedList(pagedTracks);
        }
    }
}
