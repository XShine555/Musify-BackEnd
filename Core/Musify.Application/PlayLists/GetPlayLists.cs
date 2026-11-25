using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.PlayLists
{
    public union GetPlayListsResult(PaginatedResponse<PlayListApplicationResponse>);

    public record GetPlayListsQuery(int PageNumber, int PageSize, long? RequestingUserId)
        : IQuery<GetPlayListsResult>;

    public class GetPlayListsQueryHandler(IDatabase database)
        : IQueryHandler<GetPlayListsQuery, GetPlayListsResult>
    {
        public async ValueTask<GetPlayListsResult> Handle(GetPlayListsQuery request, CancellationToken cancellationToken)
        {
            var playListsQuery = database.PlayLists
                .AsNoTracking()
                .IncludeAcceptedCoAuthors()
                .Where(p => p.Visibility == PlaylistVisibility.Public)
                .Where(p => p.LifeCycleStatus == LifeCycleStatus.Active);

            var totalCount = await playListsQuery.CountAsync(cancellationToken);

            var pagedEntities = await playListsQuery
                .OrderBy(p => p.Id)
                .Select(p => new
                {
                    PlayList = p,
                    TrackCount = p.PlayListTracks.Count(plt => plt.Track.LifeCycleStatus == LifeCycleStatus.Active),
                    CoverTrackIds = p.PlayListTracks
                        .OrderBy(plt => plt.Position)
                        .Take(PlayListApplicationResponse.CoverTrackCount)
                        .Select(plt => plt.TrackId)
                        .ToList()
                })
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var pagedPlayLists = new StaticPagedList<PlayListApplicationResponse>(
                pagedEntities.Select(entry =>
                    PlayListApplicationResponse.FromEntity(
                        entry.PlayList,
                        entry.TrackCount,
                        entry.CoverTrackIds,
                        request.RequestingUserId)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<PlayListApplicationResponse>.FromPagedList(pagedPlayLists);
        }
    }
}
