using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Likes
{
    public union GetLikedTracksResult(PaginatedResponse<AddedTrackApplicationResponse>, ValidationFailed);

    public record GetLikedTracksQuery(
        long UserId,
        int PageNumber,
        int PageSize)
        : IQuery<GetLikedTracksResult>;

    public class GetLikedTracksQueryHandler(IDatabase database)
        : IQueryHandler<GetLikedTracksQuery, GetLikedTracksResult>
    {
        public async ValueTask<GetLikedTracksResult> Handle(GetLikedTracksQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var likesQuery = database.TrackLikes
                .AsNoTracking()
                .Include(like => like.Track.Owner)
                .Include(like => like.Track.Tags)
                .Include(like => like.Track.AlbumTracks)
                .ThenInclude(entry => entry.Album)
                .Include(like => like.Track.CoAuthors.Where(c => c.Status == CoAuthorStatus.Accepted))
                .ThenInclude(c => c.User)
                .Where(like => like.UserId == request.UserId && like.Track.LifeCycleStatus == LifeCycleStatus.Active);

            var totalCount = await likesQuery.CountAsync(cancellationToken);

            var pagedEntities = await likesQuery
                .OrderByDescending(like => like.CreatedAt)
                .ThenBy(like => like.Id)
                .Select(like => new
                {
                    like.Track,
                    AddedAt = like.CreatedAt,
                    ListensCount = like.Track.ListeningHistories.Count(l => l.IsCounted)
                })
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var pagedTracks = new StaticPagedList<AddedTrackApplicationResponse>(
                pagedEntities.Select(x => new AddedTrackApplicationResponse(
                    TrackApplicationResponse.FromEntity(x.Track, x.ListensCount, request.UserId),
                    x.AddedAt)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<AddedTrackApplicationResponse>.FromPagedList(pagedTracks);
        }
    }
}
