using ErrorOr;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Albums.Responses;
using Musify.Application.Albums.Services;
using Musify.Application.Contracts;

namespace Musify.Application.Albums
{
    public record ChangeAlbumCommand(
        long UserId,
        Guid AlbumId,
        string Title,
        string? Description,
        int? ReleaseYear)
        : ICommand<ErrorOr<AlbumApplicationResponse>>;

    public class ChangeAlbumCommandHandler(
        IDatabase database,
        ILogger<ChangeAlbumCommandHandler> logger)
        : ICommandHandler<ChangeAlbumCommand, ErrorOr<AlbumApplicationResponse>>
    {
        public async ValueTask<ErrorOr<AlbumApplicationResponse>> Handle(ChangeAlbumCommand request, CancellationToken cancellationToken)
        {
            var album = await database.Albums
                .SingleOrDefaultAsync(a => a.Id == request.AlbumId, cancellationToken);
            if (album == null)
            {
                logger.LogInformation("Album {AlbumId} not found", request.AlbumId);
                return Error.NotFound();
            }

            if (album.OwnerUserId != request.UserId)
            {
                logger.LogWarning("Album {AlbumId} does not belong to user {UserId}", request.AlbumId, request.UserId);
                return Error.Unauthorized();
            }

            var title = request.Title.Trim();

            album.Title = title;
            album.NormalizedTitle = title.ToUpperInvariant();
            album.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            album.ReleaseYear = request.ReleaseYear;

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change album {AlbumId}", request.AlbumId);
                return Error.Failure(description: $"Failed to change album {request.AlbumId}");
            }

            logger.LogInformation("Changed album {AlbumId}", album.Id);
            return await AlbumResponseLoader.LoadAsync(database, album, cancellationToken);
        }
    }
}
