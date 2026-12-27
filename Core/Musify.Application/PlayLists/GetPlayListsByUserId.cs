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
    public union GetPlayListsByUserIdResult(PaginatedResponse<PlayListApplicationResponse>, ValidationFailed);

    public record GetPlayListsByUserIdQuery(
        long UserId,
        string? Name,
        int PageNumber,
        int PageSize,
        bool OnlyPublic,
        long? RequestingUserId)
        : IQuery<GetPlayListsByUserIdResult>;

    public class GetPlayListsByUserIdQueryHandler(IDatabase database)
        : IQueryHandler<GetPlayListsByUserIdQuery, GetPlayListsByUserIdResult>
    {
        public async ValueTask<GetPlayListsByUserIdResult> Handle(GetPlayListsByUserIdQuery request, CancellationToken cancellationToken)
        {
            var pagingError = Paging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            var playListsQuery = database.PlayLists
                .AsNoTracking()
                .IncludeAcceptedCoAuthors()
                .Where(p => p.UserId == request.UserId
                    || p.CoAuthors.Any(coAuthor =>
                        coAuthor.UserId == request.UserId && coAuthor.Status == CoAuthorStatus.Accepted))
                .Where(p => p.LifeCycleStatus == LifeCycleStatus.Active);

            if (request.OnlyPublic)
            {
                playListsQuery = playListsQuery.Where(p => p.Visibility == PlaylistVisibility.Public);
            }

            if (!string.IsNullOrEmpty(request.Name))
            {
                var normalizedName = request.Name.Trim().ToUpperInvariant();
                playListsQuery = playListsQuery.Where(p => p.NormalizedName.Contains(normalizedName));
            }

            var totalCount = await playListsQuery.CountAsync(cancellationToken);

            var pagedEntities = await playListsQuery
                .OrderBy(p => p.CreatedAt)
                .ThenBy(p => p.Id)
                .SelectRow()
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var pagedPlayLists = new StaticPagedList<PlayListApplicationResponse>(
                pagedEntities.Select(row => row.ToResponse(request.RequestingUserId)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<PlayListApplicationResponse>.FromPagedList(pagedPlayLists);
        }
    }
}
