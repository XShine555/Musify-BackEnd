using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration.Responses;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union GetAdminOverviewResult(AdminOverviewApplicationResponse, ValidationFailed);

    public record GetAdminOverviewQuery(int RecentActivityCount)
        : IQuery<GetAdminOverviewResult>;

    public class GetAdminOverviewQueryHandler(IDatabase database)
        : IQueryHandler<GetAdminOverviewQuery, GetAdminOverviewResult>
    {
        public const int MaximumRecentActivityCount = 50;

        public async ValueTask<GetAdminOverviewResult> Handle(
            GetAdminOverviewQuery request,
            CancellationToken cancellationToken)
        {
            if (request.RecentActivityCount < 1 || request.RecentActivityCount > MaximumRecentActivityCount)
            {
                return new ValidationFailed([new ValidationIssue(
                    nameof(request.RecentActivityCount),
                    $"The recent activity count must be between 1 and {MaximumRecentActivityCount}.")]);
            }

            var trackCount = await database.Tracks
                .AsNoTracking()
                .CountAsync(track => track.LifeCycleStatus == LifeCycleStatus.Active, cancellationToken);
            var playListCount = await database.PlayLists
                .AsNoTracking()
                .CountAsync(playList => playList.LifeCycleStatus == LifeCycleStatus.Active, cancellationToken);
            var albumCount = await database.Albums
                .AsNoTracking()
                .CountAsync(album => album.LifeCycleStatus == LifeCycleStatus.Active, cancellationToken);

            var recentActivities = await database.AdminActivities
                .AsNoTracking()
                .Include(activity => activity.Actor)
                .OrderByDescending(activity => activity.OccurredAt)
                .ThenBy(activity => activity.Id)
                .Take(request.RecentActivityCount)
                .ToListAsync(cancellationToken);

            return new AdminOverviewApplicationResponse(
                trackCount,
                playListCount,
                albumCount,
                recentActivities.Select(AdminActivityApplicationResponse.FromEntity).ToList());
        }
    }
}
