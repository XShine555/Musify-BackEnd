using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Responses;
using Musify.Domain.Entities.PlayLists;

namespace Musify.Application.PlayLists.Services
{
    public static class PlayListResponseLoader
    {
        public static async Task<PlayListApplicationResponse> LoadAsync(
            IDatabase database,
            PlayList playList,
            CancellationToken cancellationToken)
        {
            var coverTrackIds = await database.PlayListHasTracks
                .AsNoTracking()
                .Where(playListTrack => playListTrack.PlayListId == playList.Id)
                .OrderBy(playListTrack => playListTrack.Position)
                .Take(PlayListApplicationResponse.CoverTrackCount)
                .Select(playListTrack => playListTrack.TrackId)
                .ToListAsync(cancellationToken);

            return PlayListApplicationResponse.FromEntity(playList, coverTrackIds);
        }
    }
}
