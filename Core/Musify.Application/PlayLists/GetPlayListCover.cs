using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union GetPlayListCoverResult(CoverLocation, NotFound, ValidationFailed);

    public record GetPlayListCoverQuery(Guid PlayListId, PictureSize Size, long? RequestingUserId)
        : IQuery<GetPlayListCoverResult>;

    public class GetPlayListCoverQueryHandler(
        IDatabase database,
        PlayListAccess playListAccess,
        CoverLocator coverLocator,
        PlayListConfiguration playListConfiguration)
        : IQueryHandler<GetPlayListCoverQuery, GetPlayListCoverResult>
    {
        public async ValueTask<GetPlayListCoverResult> Handle(GetPlayListCoverQuery request, CancellationToken cancellationToken)
        {
            if (!Enum.IsDefined(request.Size))
                return new ValidationFailed("Unsupported picture size.");

            var playList = await database.PlayLists
                .AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == request.PlayListId, cancellationToken);

            if (playList == null)
                return new NotFound($"Playlist {request.PlayListId} not found");

            if (playList.LifeCycleStatus != LifeCycleStatus.Active)
                return new NotFound($"Playlist {request.PlayListId} not found");

            if (!await playListAccess.CanViewAsync(playList, request.RequestingUserId, cancellationToken))
                return new NotFound($"Playlist {request.PlayListId} is private and not accessible to user {request.RequestingUserId}");

            var pictures = playList.Pictures;
            if (pictures == null)
                return new NotFound($"Cover picture for playlist {request.PlayListId} not found");

            var location = coverLocator.Find(
                playListConfiguration.Routes,
                new CoverNames(pictures.SmallName, pictures.MediumName, pictures.LargeName),
                request.Size,
                isPublic: playList.Visibility == PlaylistVisibility.Public);
            if (location == null)
                return new NotFound($"Cover picture for playlist {request.PlayListId} not found");

            return location;
        }
    }
}
