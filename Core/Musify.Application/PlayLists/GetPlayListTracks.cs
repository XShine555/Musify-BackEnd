using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.PlayLists
{
    public union GetPlayListTracksResult(PaginatedResponse<AddedTrackApplicationResponse>, NotFound, ValidationFailed);

    public record GetPlayListTracksQuery(
        Guid PlayListId,
        int PageNumber,
        int PageSize,
        long? RequestingUserId)
        : IQuery<GetPlayListTracksResult>;

    public class GetPlayListTracksQueryHandler(IDatabase database, PlayListAccess playListAccess)
        : IQueryHandler<GetPlayListTracksQuery, GetPlayListTracksResult>
    {
        public async ValueTask<GetPlayListTracksResult> Handle(GetPlayListTracksQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var playList = await database.PlayLists
                .AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == request.PlayListId, cancellationToken);

            if (playList == null)
                return new NotFound($"Playlist {request.PlayListId} not found");

            if (playList.LifeCycleStatus != LifeCycleStatus.Active)
                return new NotFound($"Playlist {request.PlayListId} not found");

            if (!await playListAccess.CanViewAsync(playList, request.RequestingUserId, cancellationToken))
                return new NotFound($"Playlist {request.PlayListId} is private and not accessible to user {request.RequestingUserId}");

            var tracksQuery = database.PlayListHasTracks
                .AsNoTracking()
                .Include(plt => plt.Track.Owner)
                .Include(plt => plt.Track.Tags)
                .Include(plt => plt.Track.AlbumTracks)
                .ThenInclude(entry => entry.Album)
                .Include(plt => plt.Track.CoAuthors.Where(c => c.Status == CoAuthorStatus.Accepted))
                .ThenInclude(c => c.User)
                .Where(plt => plt.PlayListId == request.PlayListId)
                .Where(plt => plt.Track.LifeCycleStatus == LifeCycleStatus.Active);

            var totalCount = await tracksQuery.CountAsync(cancellationToken);

            var pagedEntities = await tracksQuery
                .OrderBy(plt => plt.Position)
                .ThenBy(plt => plt.Id)
                .Select(plt => new
                {
                    plt.Track,
                    plt.AddedAt,
                    ListensCount = plt.Track.ListeningHistories.Count(l => l.IsCounted)
                })
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var pagedTracks = new StaticPagedList<AddedTrackApplicationResponse>(
                pagedEntities.Select(x => new AddedTrackApplicationResponse(
                    TrackApplicationResponse.FromEntity(x.Track, x.ListensCount, request.RequestingUserId),
                    x.AddedAt)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<AddedTrackApplicationResponse>.FromPagedList(pagedTracks);
        }
    }
}
