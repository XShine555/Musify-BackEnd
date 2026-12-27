using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union CreatePlayListResult(PlayListApplicationResponse, NotFound, ValidationFailed, Conflict, Failure);

    public record CreatePlayListCommand(
        long UserId,
        string Name,
        string? Description,
        Guid? PictureIntentId,
        PlaylistVisibility Visibility)
        : ICommand<CreatePlayListResult>;

    public class CreatePlayListCommandHandler(
        IDatabase database,
        UploadProcessingStarter uploadProcessingStarter,
        ILogger<CreatePlayListCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        PlayListConfiguration playListConfiguration)
        : ICommandHandler<CreatePlayListCommand, CreatePlayListResult>
    {
        public async ValueTask<CreatePlayListResult> Handle(CreatePlayListCommand request, CancellationToken cancellationToken)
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

            var playList = new PlayList
            {
                UserId = request.UserId,
                Name = request.Name,
                NormalizedName = request.Name
            };
            PlayListChangeService.ApplyDetails(playList, request.Name, request.Description, request.Visibility);

            var result = request.PictureIntentId.HasValue
                ? await SaveWithPictureAsync(playList, request.PictureIntentId.Value, cancellationToken)
                : await SaveWithoutPictureAsync(playList, cancellationToken);

            return result switch
            {
                Success => PlayListApplicationResponse.FromEntity(
                    playList,
                    ownerName,
                    trackCount: 0,
                    coverTrackIds: [],
                    requestingUserId: request.UserId),
                NotFound error => error,
                ValidationFailed error => error,
                Conflict error => error,
                Failure error => error,
            };
        }

        Task<UploadProcessingStartResult> SaveWithPictureAsync(
            PlayList playList,
            Guid pictureIntentId,
            CancellationToken cancellationToken) =>
            uploadProcessingStarter.StartAsync(
                playList.UserId,
                [new ExpectedUpload(pictureIntentId, UploadIntentPurpose.PlayListPicture)],
                $"create playlist {playList.Id} for user {playList.UserId}",
                intents => AddPlayListWithPicture(playList, intents[0]),
                cancellationToken);

        CreatePlayListResourcesEvent AddPlayListWithPicture(PlayList playList, UploadIntent pictureIntent)
        {
            var pictureKey = playListConfiguration.Routes.BuildOriginalPicturePath(playList.UserId, pictureIntent.ObjectName);
            var images = playListConfiguration.Routes.BuildImageSizes(playListConfiguration.PicturesSizes);

            playList.Pictures = CoverPictures.CreateUnprocessed(pictureIntent.ObjectName, pictureKey);
            database.PlayLists.Add(playList);

            return new CreatePlayListResourcesEvent(
                playList.Id,
                pictureIntent.Id,
                storageConfiguration.Bucket,
                pictureIntent.Key,
                pictureKey,
                images.Small,
                images.Medium,
                images.Large);
        }

        async Task<UploadProcessingStartResult> SaveWithoutPictureAsync(PlayList playList, CancellationToken cancellationToken)
        {
            database.PlayLists.Add(playList);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to save playlist for user {UserId}", playList.UserId);
                return new Failure($"Failed to create playlist for user {playList.UserId}");
            }

            logger.LogInformation("Created playlist {PlayListId} for user {UserId}", playList.Id, playList.UserId);
            return new Success();
        }
    }
}
