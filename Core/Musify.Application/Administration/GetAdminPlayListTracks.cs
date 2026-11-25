using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration.Responses;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union GetAdminPlayListTracksResult(AdminCollectionTracksApplicationResponse, NotFound);

    public record GetAdminPlayListTracksQuery(Guid PlayListId)
        : IQuery<GetAdminPlayListTracksResult>;

    public class GetAdminPlayListTracksQueryHandler(IDatabase database)
        : IQueryHandler<GetAdminPlayListTracksQuery, GetAdminPlayListTracksResult>
    {
        public async ValueTask<GetAdminPlayListTracksResult> Handle(
            GetAdminPlayListTracksQuery request,
            CancellationToken cancellationToken)
        {
            var playListExists = await database.PlayLists
                .AsNoTracking()
                .AnyAsync(playList => playList.Id == request.PlayListId, cancellationToken);
            if (!playListExists)
                return new NotFound($"Playlist {request.PlayListId} not found");

            var tracks = await database.PlayListHasTracks
                .AsNoTracking()
                .Include(link => link.Track.Owner)
                .Where(link => link.PlayListId == request.PlayListId)
                .Where(link => link.Track.LifeCycleStatus == LifeCycleStatus.Active)
                .OrderBy(link => link.Position)
                .ThenBy(link => link.AddedAt)
                .ThenBy(link => link.Id)
                .Select(link => link.Track)
                .ToListAsync(cancellationToken);

            return new AdminCollectionTracksApplicationResponse(
                tracks.Select(AdminCollectionTrackApplicationResponse.FromEntity).ToList());
        }
    }
}
