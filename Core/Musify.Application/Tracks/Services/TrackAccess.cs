using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks.Services
{
    public class TrackAccess(IDatabase database)
    {
        public static bool IsOwner(Track track, long userId) => track.OwnerUserId == userId;

        public async Task<bool> CanEditAsync(Track track, long userId, CancellationToken cancellationToken)
        {
            if (IsOwner(track, userId))
                return true;

            return await IsAcceptedCoAuthorAsync(track.Id, userId, cancellationToken);
        }

        public async Task<bool> IsAcceptedCoAuthorAsync(Guid trackId, long userId, CancellationToken cancellationToken) =>
            await database.TrackCoAuthors
                .AsNoTracking()
                .AnyAsync(
                    coAuthor => coAuthor.TrackId == trackId
                        && coAuthor.UserId == userId
                        && coAuthor.Status == CoAuthorStatus.Accepted,
                    cancellationToken);

        public static ResourceRole GetRole(Track track, long? requestingUserId)
        {
            if (!requestingUserId.HasValue)
                return ResourceRole.None;

            if (IsOwner(track, requestingUserId.Value))
                return ResourceRole.Owner;

            var isCoAuthor = track.CoAuthors.Any(coAuthor =>
                coAuthor.UserId == requestingUserId.Value && coAuthor.Status == CoAuthorStatus.Accepted);

            return isCoAuthor ? ResourceRole.CoAuthor : ResourceRole.None;
        }
    }
}
