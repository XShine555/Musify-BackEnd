using ErrorOr;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public record ChangePlayListImageCommand(
        long UserId,
        Guid PlayListId,
        Guid ImageIntentId)
        : ICommand<ErrorOr<PlayListApplicationResponse>>;

    public class ChangePlayListImageCommandHandler(
        IEventBus eventBus,
        IDatabase database,
        UploadIntentValidator uploadIntentValidator,
        ILogger<ChangePlayListImageCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        PlayListConfiguration playListConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration)
        : ICommandHandler<ChangePlayListImageCommand, ErrorOr<PlayListApplicationResponse>>
    {
        public async ValueTask<ErrorOr<PlayListApplicationResponse>> Handle(ChangePlayListImageCommand request, CancellationToken cancellationToken)
        {
            var playListEntity = await database.PlayLists.SingleOrDefaultAsync(pl => pl.Id == request.PlayListId, cancellationToken);
            if (playListEntity == null)
            {
                logger.LogInformation("Playlist {PlayListId} not found", request.PlayListId);
                return Error.NotFound();
            }

            if (playListEntity.UserId != request.UserId)
            {
                logger.LogWarning("User {UserId} is not the owner of playlist {PlayListId}", request.UserId, request.PlayListId);
                return Error.Forbidden();
            }

            var validation = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration,
                request.ImageIntentId,
                request.UserId,
                UploadIntentPurpose.PlayListPicture,
                cancellationToken);
            if (validation.IsError)
                return validation.Errors;

            var pictureIntent = validation.Value;
            pictureIntent.Consume();
            playListEntity.Pictures = new PlayListPictures
            {
                OriginalName = pictureIntent.ObjectName,
                SmallName = pictureIntent.ObjectName,
                MediumName = pictureIntent.ObjectName,
                LargeName = pictureIntent.ObjectName
            };
            var finalPictureKey = playListConfiguration.Routes.BuildOriginalPicturePath(request.UserId, pictureIntent.ObjectName);

            var publishResult = await PublishChangePlayListPictureSourceEventAsync(
                playListEntity.Id, pictureIntent, finalPictureKey, cancellationToken);
            if (publishResult.IsError)
                return publishResult.Errors;

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                logger.LogWarning(exception, "Upload intent changed concurrently");
                return await UploadIntentValidator.CreateConcurrencyErrorAsync(exception, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change picture of playlist {PlayListId}", playListEntity.Id);
                return Error.Failure(description: $"Failed to change picture of playlist {playListEntity.Id}");
            }

            logger.LogInformation("Changed picture of playlist {PlayListId}", playListEntity.Id);
            return await PlayListResponseLoader.LoadAsync(database, playListEntity, cancellationToken);
        }

        async Task<ErrorOr<Success>> PublishChangePlayListPictureSourceEventAsync(
            Guid playListId,
            UploadIntent pictureIntent,
            string finalPictureKey,
            CancellationToken cancellationToken)
        {
            try
            {
                await eventBus.PublishAsync(
                    new ChangePlayListPictureSourceEvent(
                        playListId,
                        pictureIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        finalPictureKey,
                        new ImageSize(
                            playListConfiguration.Routes.SmallPicturesPath,
                            playListConfiguration.PicturesSizes.SmallPictureWidth,
                            playListConfiguration.PicturesSizes.SmallPictureHeight),
                        new ImageSize(
                            playListConfiguration.Routes.MediumPicturesPath,
                            playListConfiguration.PicturesSizes.MediumPictureWidth,
                            playListConfiguration.PicturesSizes.MediumPictureHeight),
                        new ImageSize(
                            playListConfiguration.Routes.LargePicturesPath,
                            playListConfiguration.PicturesSizes.LargePictureWidth,
                            playListConfiguration.PicturesSizes.LargePictureHeight)),
                    cancellationToken);
                return new Success();
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish change playlist picture source event for playlist {PlayListId}", playListId);
                return Error.Failure(description: $"Failed to publish change playlist picture source event for playlist {playListId}");
            }
        }
    }
}
