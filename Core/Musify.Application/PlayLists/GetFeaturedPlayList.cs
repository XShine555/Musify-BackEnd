using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union GetFeaturedPlayListResult(FeaturedPlayListApplicationResponse, NotFound);

    public record GetFeaturedPlayListQuery(long? RequestingUserId) : IQuery<GetFeaturedPlayListResult>;

    public class GetFeaturedPlayListQueryHandler(IDatabase database)
        : IQueryHandler<GetFeaturedPlayListQuery, GetFeaturedPlayListResult>
    {
        const int MostPlayedTrackCount = 5;

        public async ValueTask<GetFeaturedPlayListResult> Handle(
            GetFeaturedPlayListQuery request,
            CancellationToken cancellationToken)
        {
            // Its owner can hide the playlist after an administrator chose it.
            var row = await database.PlayLists
                .AsNoTracking()
                .IncludeAcceptedCoAuthors()
                .Where(playList => playList.FeaturedAt.HasValue)
                .Where(playList => playList.Visibility == PlaylistVisibility.Public)
                .Where(playList => playList.LifeCycleStatus == LifeCycleStatus.Active)
                .OrderByDescending(playList => playList.FeaturedAt)
                .SelectRow()
                .FirstOrDefaultAsync(cancellationToken);
            if (row == null)
                return new NotFound("No playlist is featured");

            var durationSeconds = await database.PlayListHasTracks
                .Where(link => link.PlayListId == row.PlayList.Id && link.Track.LifeCycleStatus == LifeCycleStatus.Active)
                .SumAsync(link => link.Track.DurationSeconds, cancellationToken);

            var mostPlayedTracks = await database.Tracks
                .AsNoTracking()
                .IncludeResponseDetails()
                .Where(track => track.LifeCycleStatus == LifeCycleStatus.Active)
                .Where(track => database.PlayListHasTracks.Any(link =>
                    link.PlayListId == row.PlayList.Id && link.TrackId == track.Id))
                .Select(track => new
                {
                    Track = track,
                    ListensCount = track.ListeningHistories.Count(listen => listen.IsCounted)
                })
                .OrderByDescending(item => item.ListensCount)
                .ThenBy(item => item.Track.Title)
                .ThenBy(item => item.Track.Id)
                .Take(MostPlayedTrackCount)
                .ToListAsync(cancellationToken);

            return new FeaturedPlayListApplicationResponse(
                row.ToResponse(request.RequestingUserId),
                durationSeconds,
                mostPlayedTracks
                    .Select(item => TrackApplicationResponse.FromEntity(
                        item.Track,
                        item.ListensCount,
                        request.RequestingUserId))
                    .ToList());
        }
    }
}
