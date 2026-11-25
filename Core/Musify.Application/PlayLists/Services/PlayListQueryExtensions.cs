using Microsoft.EntityFrameworkCore;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists.Services
{
    public static class PlayListQueryExtensions
    {
        public static IQueryable<PlayList> IncludeAcceptedCoAuthors(this IQueryable<PlayList> query) =>
            query
                .Include(playList => playList.CoAuthors.Where(coAuthor => coAuthor.Status == CoAuthorStatus.Accepted))
                .ThenInclude(coAuthor => coAuthor.User);
    }
}
