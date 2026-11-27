using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration.Models;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;
using X.PagedList;
using X.PagedList.EF;

namespace Musify.Application.Administration
{
    public union GetAdminTracksResult(PaginatedResponse<AdminTrackApplicationResponse>, ValidationFailed);

    public record GetAdminTracksQuery(
        string? Search,
        IReadOnlyCollection<long>? OwnerUserIds,
        Genre? Genre,
        AdminTrackPublicationStatus? Status,
        int PageNumber,
        int PageSize)
        : IQuery<GetAdminTracksResult>;

    public class GetAdminTracksQueryHandler(IDatabase database)
        : IQueryHandler<GetAdminTracksQuery, GetAdminTracksResult>
    {
        public const int MaximumOwnerFilterCount = 50;

        public async ValueTask<GetAdminTracksResult> Handle(GetAdminTracksQuery request, CancellationToken cancellationToken)
        {
            var pagingError = AdminPaging.Validate(request.PageNumber, request.PageSize);
            if (pagingError != null)
                return pagingError;

            if (request.OwnerUserIds?.Count > MaximumOwnerFilterCount)
            {
                return new ValidationFailed([new ValidationIssue(
                    nameof(request.OwnerUserIds),
                    $"At most {MaximumOwnerFilterCount} owners can be filtered at once.")]);
            }

            var tracksQuery = database.Tracks
                .AsNoTracking()
                .Include(track => track.Owner)
                .Include(track => track.Tags)
                .IncludeAcceptedCoAuthors()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var normalizedSearch = request.Search.Trim().ToUpperInvariant();
                tracksQuery = tracksQuery.Where(track =>
                    track.NormalizedTitle.Contains(normalizedSearch)
                    || track.Owner.NormalizedName.Contains(normalizedSearch));
            }

            if (request.OwnerUserIds is { Count: > 0 } ownerUserIds)
            {
                var ownerUserIdList = ownerUserIds.Distinct().ToList();
                tracksQuery = tracksQuery.Where(track => ownerUserIdList.Contains(track.OwnerUserId));
            }

            if (request.Genre.HasValue)
            {
                var genre = request.Genre.Value;
                tracksQuery = tracksQuery.Where(track => track.Tags.Any(tag => tag.Tag == genre));
            }

            if (request.Status.HasValue)
            {
                var isPublished = request.Status.Value == AdminTrackPublicationStatus.Published;
                tracksQuery = tracksQuery.Where(track =>
                    (track.Audio.TranscodeStatus == ProcessingStatus.Completed
                        && track.LifeCycleStatus == LifeCycleStatus.Active) == isPublished);
            }

            var totalCount = await tracksQuery.CountAsync(cancellationToken);

            var pagedTracks = await tracksQuery
                .OrderByDescending(track => track.CreatedAt)
                .ThenBy(track => track.Id)
                .ToPagedListAsync(request.PageNumber, request.PageSize, totalCount, cancellationToken);

            var page = new StaticPagedList<AdminTrackApplicationResponse>(
                pagedTracks.Select(AdminTrackApplicationResponse.FromEntity),
                pagedTracks.PageNumber, pagedTracks.PageSize, pagedTracks.TotalItemCount);

            return PaginatedResponse<AdminTrackApplicationResponse>.FromPagedList(page);
        }
    }
}
