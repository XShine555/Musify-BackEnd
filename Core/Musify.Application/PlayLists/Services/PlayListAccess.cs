using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists.Services
{
    public class PlayListAccess(IDatabase database)
    {
        public static bool IsOwner(PlayList playList, long userId) => playList.UserId == userId;

        public async Task<bool> CanEditAsync(PlayList playList, long userId, CancellationToken cancellationToken)
        {
            if (IsOwner(playList, userId))
                return true;

            return await IsAcceptedCoAuthorAsync(playList.Id, userId, cancellationToken);
        }

        public async Task<bool> CanViewAsync(PlayList playList, long? userId, CancellationToken cancellationToken)
        {
            if (playList.Visibility == PlaylistVisibility.Public)
                return true;

            if (!userId.HasValue)
                return false;

            return await CanEditAsync(playList, userId.Value, cancellationToken);
        }

        public async Task<bool> IsAcceptedCoAuthorAsync(
            Guid playListId,
            long userId,
            CancellationToken cancellationToken) =>
            await database.PlayListCoAuthors
                .AsNoTracking()
                .AnyAsync(
                    coAuthor => coAuthor.PlayListId == playListId
                        && coAuthor.UserId == userId
                        && coAuthor.Status == CoAuthorStatus.Accepted,
                    cancellationToken);

        public static ResourceRole GetRole(PlayList playList, long? requestingUserId)
        {
            if (!requestingUserId.HasValue)
                return ResourceRole.None;

            if (IsOwner(playList, requestingUserId.Value))
                return ResourceRole.Owner;

            var isCoAuthor = playList.CoAuthors.Any(coAuthor =>
                coAuthor.UserId == requestingUserId.Value && coAuthor.Status == CoAuthorStatus.Accepted);

            return isCoAuthor ? ResourceRole.CoAuthor : ResourceRole.None;
        }
    }
}
