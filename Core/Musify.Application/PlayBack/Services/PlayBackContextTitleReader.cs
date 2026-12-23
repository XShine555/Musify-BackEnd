using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayLists.Services;
using Musify.Domain.ValueObjects;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Services
{
    /// <summary>Names the source of the queue. Contexts without a stored name, or no longer visible, have none.</summary>
    public sealed class PlayBackContextTitleReader(IDatabase database, PlayListAccess playListAccess)
    {
        public async Task<string?> ReadAsync(
            long userId,
            PlayBackContext? context,
            CancellationToken cancellationToken)
        {
            return context switch
            {
                PlaylistPlayBackContext playList => await ReadPlayListAsync(userId, playList.Id, cancellationToken),
                AlbumPlayBackContext album => await database.Albums
                    .Where(candidate => candidate.Id == album.Id && candidate.LifeCycleStatus == LifeCycleStatus.Active)
                    .Select(candidate => candidate.Title)
                    .SingleOrDefaultAsync(cancellationToken),
                MixPlayBackContext mix => await database.Mixes
                    .Where(candidate => candidate.Id == mix.Id && candidate.UserId == userId)
                    .Select(candidate => candidate.Title)
                    .SingleOrDefaultAsync(cancellationToken),
                TrackPlayBackContext track => await database.Tracks
                    .Where(candidate => candidate.Id == track.Id && candidate.LifeCycleStatus == LifeCycleStatus.Active)
                    .Select(candidate => candidate.Title)
                    .SingleOrDefaultAsync(cancellationToken),
                _ => null
            };
        }

        async Task<string?> ReadPlayListAsync(long userId, Guid playListId, CancellationToken cancellationToken)
        {
            var playList = await database.PlayLists
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    candidate => candidate.Id == playListId && candidate.LifeCycleStatus == LifeCycleStatus.Active,
                    cancellationToken);

            if (playList == null || !await playListAccess.CanViewAsync(playList, userId, cancellationToken))
                return null;

            return playList.Name;
        }
    }
}
