using Microsoft.EntityFrameworkCore;
using Musify.Application.PlayLists.Models;
using Musify.Application.PlayLists.Responses;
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

        public static IQueryable<PlayListRow> SelectRow(this IQueryable<PlayList> query) =>
            query.Select(playList => new PlayListRow(
                playList,
                playList.User.Name,
                playList.PlayListTracks.Count(link => link.Track.LifeCycleStatus == LifeCycleStatus.Active),
                playList.PlayListTracks
                    .Where(link => link.Track.LifeCycleStatus == LifeCycleStatus.Active)
                    .OrderBy(link => link.Position)
                    .Take(PlayListApplicationResponse.CoverTrackCount)
                    .Select(link => link.TrackId)
                    .ToList()));
    }
}
