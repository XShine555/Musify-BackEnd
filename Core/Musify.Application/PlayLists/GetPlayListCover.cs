using Mediator;
using Microsoft.EntityFrameworkCore;
using MimeMapping;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union GetPlayListCoverResult(PlayListCoverLocation, NotFound, ValidationFailed);

    public record GetPlayListCoverQuery(Guid PlayListId, PictureSize Size, long? RequestingUserId)
        : IQuery<GetPlayListCoverResult>;

    public class GetPlayListCoverQueryHandler(
        IDatabase database,
        PlayListAccess playListAccess,
        ApplicationStorageConfiguration storageConfiguration,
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

            var routes = playListConfiguration.Routes;
            var (name, key) = request.Size switch
            {
                PictureSize.Small => (pictures.SmallName, BuildKey(routes.BuildSmallPicturePath, pictures.SmallName)),
                PictureSize.Medium => (pictures.MediumName, BuildKey(routes.BuildMediumPicturePath, pictures.MediumName)),
                PictureSize.Large => (pictures.LargeName, BuildKey(routes.BuildLargePicturePath, pictures.LargeName)),
                _ => throw new ArgumentOutOfRangeException(nameof(request), request.Size, "Unsupported picture size.")
            };

            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(key))
                return new NotFound($"Cover picture for playlist {request.PlayListId} not found");

            var contentType = MimeUtility.GetMimeMapping(name);
            return new PlayListCoverLocation(storageConfiguration.Bucket, key, contentType, playList.Visibility == PlaylistVisibility.Public);
        }

        static string? BuildKey(Func<string, string> builder, string? name)
            => string.IsNullOrEmpty(name) ? null : builder(name);
    }
}
