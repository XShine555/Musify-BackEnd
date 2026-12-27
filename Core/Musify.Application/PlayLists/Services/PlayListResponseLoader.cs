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
            long requestingUserId,
            CancellationToken cancellationToken)
        {
            var row = await database.PlayLists
                .AsNoTracking()
                .IncludeAcceptedCoAuthors()
                .Where(candidate => candidate.Id == playList.Id)
                .SelectRow()
                .SingleAsync(cancellationToken);

            return row.ToResponse(requestingUserId);
        }
    }
}
