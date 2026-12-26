using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Tracks
{
    public union GetTracksByUserIdResult(PaginatedResponse<TrackApplicationResponse>);

    public record GetTracksByUserIdQuery(
        long UserId,
        string? Name,
        int PageNumber,
        int PageSize,
        long? RequestingUserId,
        string? Search,
        Genre? Genre,
        ProcessingStatus? AudioStatus)
        : IQuery<GetTracksByUserIdResult>;

    public class GetTracksByUserIdQueryHandler(IDatabase database)
        : IQueryHandler<GetTracksByUserIdQuery, GetTracksByUserIdResult>
    {
        public async ValueTask<GetTracksByUserIdResult> Handle(GetTracksByUserIdQuery request, CancellationToken cancellationToken)
        {
            var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
            var pageSize = request.PageSize < 1 ? 10 : Math.Min(request.PageSize, Paging.MaximumPageSize);

            var tracksQuery = database.Tracks
                .AsNoTracking()
                .Include(track => track.Owner)
                .Include(track => track.Tags)
                .IncludeAcceptedCoAuthors()
                .IncludeAlbums()
                .Where(track => track.OwnerUserId == request.UserId
                    || track.CoAuthors.Any(coAuthor =>
                        coAuthor.UserId == request.UserId && coAuthor.Status == CoAuthorStatus.Accepted));

            if (request.RequestingUserId == request.UserId)
            {
                tracksQuery = tracksQuery.Where(track => track.LifeCycleStatus != LifeCycleStatus.Removing);
            }
            else
            {
                tracksQuery = tracksQuery.Where(track => track.LifeCycleStatus == LifeCycleStatus.Active);
            }

            if (!string.IsNullOrEmpty(request.Name))
            {
                var normalizedName = request.Name.Trim().ToUpperInvariant();
                tracksQuery = tracksQuery.Where(track => track.NormalizedTitle.Contains(normalizedName));
            }

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.Trim().ToUpperInvariant();
                tracksQuery = tracksQuery.Where(track =>
                    (track.NormalizedTitle + " " + track.Owner.NormalizedName).Contains(search));
            }

            if (request.Genre.HasValue)
                tracksQuery = tracksQuery.Where(track => track.Tags.Any(tag => tag.Tag == request.Genre.Value));

            if (request.AudioStatus.HasValue)
                tracksQuery = tracksQuery.Where(track => track.Audio.TranscodeStatus == request.AudioStatus.Value);

            var totalCount = await tracksQuery.CountAsync(cancellationToken);

            var pagedEntities = await tracksQuery
                .OrderBy(track => track.CreatedAt)
                .ThenBy(track => track.Id)
                .Select(track => new { Track = track, ListensCount = track.ListeningHistories.Count(l => l.IsCounted) })
                .ToPagedListAsync(pageNumber, pageSize, totalCount, cancellationToken);

            var pagedTracks = new StaticPagedList<TrackApplicationResponse>(
                pagedEntities.Select(x => TrackApplicationResponse.FromEntity(x.Track, x.ListensCount, request.RequestingUserId)),
                pagedEntities.PageNumber, pagedEntities.PageSize, pagedEntities.TotalItemCount);

            return PaginatedResponse<TrackApplicationResponse>.FromPagedList(pagedTracks);
        }
    }
}
