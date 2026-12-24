using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Albums.Responses;
using Musify.Application.Albums.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Albums
{
    public union ChangeAlbumImageResult(AlbumApplicationResponse, NotFound, Forbidden, Failure, ValidationFailed, Conflict);

    public record ChangeAlbumImageCommand(
        long UserId,
        Guid AlbumId,
        Guid ImageIntentId)
        : ICommand<ChangeAlbumImageResult>;

    public class ChangeAlbumImageCommandHandler(
        IDatabase database,
        AlbumPictureService pictureService,
        ILogger<ChangeAlbumImageCommandHandler> logger)
        : ICommandHandler<ChangeAlbumImageCommand, ChangeAlbumImageResult>
    {
        public async ValueTask<ChangeAlbumImageResult> Handle(ChangeAlbumImageCommand request, CancellationToken cancellationToken)
        {
            var album = await database.Albums
                .SingleOrDefaultAsync(a => a.Id == request.AlbumId, cancellationToken);
            if (album == null)
            {
                logger.LogInformation("Album {AlbumId} not found", request.AlbumId);
                return new NotFound($"Album {request.AlbumId} not found");
            }

            if (album.OwnerUserId != request.UserId)
            {
                logger.LogWarning("Album {AlbumId} does not belong to user {UserId}", request.AlbumId, request.UserId);
                return new Forbidden($"Album {request.AlbumId} does not belong to user {request.UserId}");
            }

            var change = await pictureService.ChangeAsync(album, request.UserId, request.ImageIntentId, cancellationToken);
            return change switch
            {
                Success => await AlbumResponseLoader.LoadAsync(database, album, cancellationToken),
                NotFound error => error,
                ValidationFailed error => error,
                Conflict error => error,
                Failure error => error,
            };
        }
    }
}
