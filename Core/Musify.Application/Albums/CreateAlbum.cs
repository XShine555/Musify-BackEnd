using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Albums.Responses;
using Musify.Application.Albums.Services;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public union CreateAlbumResult(AlbumApplicationResponse, NotFound, Failure, ValidationFailed, Conflict);

    public record CreateAlbumCommand(
        long UserId,
        string Title,
        string? Description,
        int? ReleaseYear,
        Guid PictureIntentId)
        : ICommand<CreateAlbumResult>;

    public class CreateAlbumCommandHandler(
        IDatabase database,
        UploadProcessingStarter uploadProcessingStarter,
        ILogger<CreateAlbumCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        AlbumConfiguration albumConfiguration)
        : ICommandHandler<CreateAlbumCommand, CreateAlbumResult>
    {
        public async ValueTask<CreateAlbumResult> Handle(CreateAlbumCommand request, CancellationToken cancellationToken)
        {
            var ownerName = await database.Users
                .AsNoTracking()
                .Where(user => user.Id == request.UserId)
                .Select(user => user.Name)
                .SingleOrDefaultAsync(cancellationToken);
            if (ownerName == null)
            {
                logger.LogWarning("User {UserId} not found", request.UserId);
                return new NotFound($"User {request.UserId} not found");
            }

            var album = new Album
            {
                OwnerUserId = request.UserId,
                Title = request.Title,
                NormalizedTitle = request.Title
            };
            AlbumChangeService.ApplyDetails(album, request.Title, request.Description, request.ReleaseYear);

            var result = await uploadProcessingStarter.StartAsync(
                request.UserId,
                [new ExpectedUpload(request.PictureIntentId, UploadIntentPurpose.AlbumPicture)],
                $"create album {album.Id} for user {request.UserId}",
                intents => AddAlbum(album, intents[0]),
                cancellationToken);

            return result switch
            {
                Success => AlbumApplicationResponse.FromEntity(album, ownerName, trackCount: 0, coverTrackIds: []),
                NotFound error => error,
                ValidationFailed error => error,
                Conflict error => error,
                Failure error => error,
            };
        }

        CreateAlbumResourcesEvent AddAlbum(Album album, UploadIntent pictureIntent)
        {
            var pictureKey = albumConfiguration.Routes.BuildOriginalPicturePath(album.OwnerUserId, pictureIntent.ObjectName);
            var images = albumConfiguration.Routes.BuildImageSizes(albumConfiguration.PicturesSizes);

            album.Pictures = CoverPictures.CreateUnprocessed(pictureIntent.ObjectName, pictureKey);
            database.Albums.Add(album);

            return new CreateAlbumResourcesEvent(
                album.Id,
                pictureIntent.Id,
                storageConfiguration.Bucket,
                pictureIntent.Key,
                pictureKey,
                images.Small,
                images.Medium,
                images.Large);
        }
    }
}
