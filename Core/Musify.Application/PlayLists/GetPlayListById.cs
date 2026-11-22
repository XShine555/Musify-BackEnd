using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Responses;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union GetPlayListByIdResult(PlayListApplicationResponse, NotFound);

    public record GetPlayListByIdQuery(Guid Id, long? RequestingUserId = null)
        : IQuery<GetPlayListByIdResult>;

    public class GetPlayListByIdQueryHandler(IDatabase database)
        : IQueryHandler<GetPlayListByIdQuery, GetPlayListByIdResult>
    {
        public async ValueTask<GetPlayListByIdResult> Handle(GetPlayListByIdQuery request, CancellationToken cancellationToken)
        {
            var entry = await database.PlayLists
                .AsNoTracking()
                .Where(p => p.Id == request.Id)
                .Select(p => new
                {
                    PlayList = p,
                    TrackCount = p.PlayListTracks.Count(plt => plt.Track.LifeCycleStatus == LifeCycleStatus.Active),
                    CoverTrackIds = p.PlayListTracks
                        .OrderBy(plt => plt.Position)
                        .Take(PlayListApplicationResponse.CoverTrackCount)
                        .Select(plt => plt.TrackId)
                        .ToList()
                })
                .SingleOrDefaultAsync(cancellationToken);

            if (entry == null)
                return new NotFound($"Playlist {request.Id} not found");

            if (entry.PlayList.LifeCycleStatus != LifeCycleStatus.Active)
                return new NotFound($"Playlist {request.Id} not found");

            if (entry.PlayList.Visibility == PlaylistVisibility.Private
                && entry.PlayList.UserId != request.RequestingUserId)
                return new NotFound($"Playlist {request.Id} is private and not owned by user {request.RequestingUserId}");

            return PlayListApplicationResponse.FromEntity(entry.PlayList, entry.TrackCount, entry.CoverTrackIds);
        }
    }
}
