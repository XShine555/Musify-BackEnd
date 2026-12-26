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
            var entry = await database.PlayLists
                .AsNoTracking()
                .IncludeAcceptedCoAuthors()
                .Where(playList => playList.FeaturedAt.HasValue)
                .Where(playList => playList.Visibility == PlaylistVisibility.Public)
                .Where(playList => playList.LifeCycleStatus == LifeCycleStatus.Active)
                .OrderByDescending(playList => playList.FeaturedAt)
                .Select(playList => new
                {
                    PlayList = playList,
                    OwnerName = playList.User.Name,
                    TrackCount = playList.PlayListTracks.Count(link =>
                        link.Track.LifeCycleStatus == LifeCycleStatus.Active),
                    DurationSeconds = playList.PlayListTracks
                        .Where(link => link.Track.LifeCycleStatus == LifeCycleStatus.Active)
                        .Sum(link => link.Track.DurationSeconds),
                    CoverTrackIds = playList.PlayListTracks
                        .Where(link => link.Track.LifeCycleStatus == LifeCycleStatus.Active)
                        .OrderBy(link => link.Position)
                        .Take(PlayListApplicationResponse.CoverTrackCount)
                        .Select(link => link.TrackId)
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (entry == null)
                return new NotFound("No playlist is featured");

            var mostPlayedTracks = await database.Tracks
                .AsNoTracking()
                .Include(track => track.Owner)
                .Include(track => track.Tags)
                .IncludeAcceptedCoAuthors()
                .IncludeAlbums()
                .Where(track => track.LifeCycleStatus == LifeCycleStatus.Active)
                .Where(track => database.PlayListHasTracks.Any(link =>
                    link.PlayListId == entry.PlayList.Id && link.TrackId == track.Id))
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
                PlayListApplicationResponse.FromEntity(
                    entry.PlayList,
                    entry.OwnerName,
                    entry.TrackCount,
                    entry.CoverTrackIds,
                    request.RequestingUserId),
                entry.DurationSeconds,
                mostPlayedTracks
                    .Select(item => TrackApplicationResponse.FromEntity(
                        item.Track,
                        item.ListensCount,
                        request.RequestingUserId))
                    .ToList());
        }
    }
}
