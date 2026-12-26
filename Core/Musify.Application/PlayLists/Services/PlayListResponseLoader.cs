using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Responses;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists.Services
{
    public static class PlayListResponseLoader
    {
        public static async Task<PlayListApplicationResponse> LoadAsync(
            IDatabase database,
            PlayList playList,
            long requestingUserId,
            CancellationToken cancellationToken)
        {
            var entry = await database.PlayLists
                .AsNoTracking()
                .Where(candidate => candidate.Id == playList.Id)
                .Select(candidate => new
                {
                    OwnerName = candidate.User.Name,
                    TrackCount = candidate.PlayListTracks.Count(track =>
                        track.Track.LifeCycleStatus == LifeCycleStatus.Active),
                    CoverTrackIds = candidate.PlayListTracks
                        .Where(track => track.Track.LifeCycleStatus == LifeCycleStatus.Active)
                        .OrderBy(track => track.Position)
                        .Take(PlayListApplicationResponse.CoverTrackCount)
                        .Select(track => track.TrackId)
                        .ToList()
                })
                .SingleAsync(cancellationToken);

            await database.PlayListCoAuthors
                .Where(coAuthor => coAuthor.PlayListId == playList.Id && coAuthor.Status == CoAuthorStatus.Accepted)
                .Include(coAuthor => coAuthor.User)
                .LoadAsync(cancellationToken);

            return PlayListApplicationResponse.FromEntity(
                playList,
                entry.OwnerName,
                entry.TrackCount,
                entry.CoverTrackIds,
                requestingUserId);
        }
    }
}
