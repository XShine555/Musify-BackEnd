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
    public union GetPlayListsResult(PaginatedResponse<PlayListApplicationResponse>, ValidationFailed);

    public record GetPlayListsQuery(string? Name, int PageNumber, int PageSize, long? RequestingUserId)
        : IQuery<GetPlayListsResult>;

    public class GetPlayListsQueryHandler(IDatabase database)
        : IQueryHandler<GetPlayListsQuery, GetPlayListsResult>
    {
        public async ValueTask<GetPlayListsResult> Handle(GetPlayListsQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var playListsQuery = database.PlayLists
                .AsNoTracking()
                .IncludeAcceptedCoAuthors()
                .Where(p => p.Visibility == PlaylistVisibility.Public)
                .Where(p => p.LifeCycleStatus == LifeCycleStatus.Active);

            var normalizedName = request.Name?.Trim().ToUpperInvariant() ?? string.Empty;
            if (normalizedName != string.Empty)
                playListsQuery = playListsQuery.Where(p => p.NormalizedName.Contains(normalizedName));

            var totalCount = await playListsQuery.CountAsync(cancellationToken);

            var pagedEntities = await playListsQuery
                .OrderByDescending(p => normalizedName != string.Empty && p.NormalizedName == normalizedName)
                .ThenByDescending(p => normalizedName != string.Empty && p.NormalizedName.StartsWith(normalizedName))
                .ThenBy(p => p.Id)
                .Select(p => new
                {
                    PlayList = p,
                    OwnerName = p.User.Name,
                    TrackCount = p.PlayListTracks.Count(plt => plt.Track.LifeCycleStatus == LifeCycleStatus.Active),
                    CoverTrackIds = p.PlayListTracks
                        .Where(plt => plt.Track.LifeCycleStatus == LifeCycleStatus.Active)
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
                        entry.OwnerName,
                        entry.TrackCount,
                        entry.CoverTrackIds,
                        request.RequestingUserId)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<PlayListApplicationResponse>.FromPagedList(pagedPlayLists);
        }
    }
}
