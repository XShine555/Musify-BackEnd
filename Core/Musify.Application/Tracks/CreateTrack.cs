using System.Diagnostics;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union CreateTrackResult(TrackApplicationResponse, NotFound, ValidationFailed, Failure, Conflict);

    public record CreateTrackCommand(
        long UserId,
        string Title,
        Guid PictureIntentId,
        Guid AudioIntentId,
        IReadOnlyCollection<Genre> Tags,
        bool IsExplicit = false)
        : ICommand<CreateTrackResult>;

    public class CreateTrackCommandHandler(
        IDatabase database,
        IEventBus eventBus,
        UploadIntentValidator uploadIntentValidator,
        ILogger<CreateTrackCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration)
        : ICommandHandler<CreateTrackCommand, CreateTrackResult>
    {
        const int TitleMaxLength = 200;

        public async ValueTask<CreateTrackResult> Handle(CreateTrackCommand request, CancellationToken cancellationToken)
        {
            var user = await database.Users
                .SingleOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);
            if (user == null)
            {
                logger.LogWarning("User {UserId} not found", request.UserId);
                return new NotFound($"User {request.UserId} not found");
            }

            var title = request.Title.Trim();
            if (title.Length == 0 || title.Length > TitleMaxLength)
            {
                logger.LogWarning("Track title for user {UserId} is empty or longer than {MaxLength} characters", request.UserId, TitleMaxLength);
                return new ValidationFailed($"Title is required and must be at most {TitleMaxLength} characters.");
            }

            if (request.PictureIntentId == request.AudioIntentId)
            {
                logger.LogWarning("User {UserId} submitted the same upload intent for picture and audio", request.UserId);
                return new ValidationFailed("Picture and audio must use different upload intents.");
            }

            var distinctTags = request.Tags.Distinct().ToList();
            if (distinctTags.Count == 0)
            {
                logger.LogWarning("Track {Title} was submitted without any tags", title);
                return new ValidationFailed("At least one tag is required.");
            }

            var tagConflicts = GenreCompatibility.FindConflicts(distinctTags);
            if (tagConflicts.Count > 0)
            {
                var conflict = tagConflicts.First();
                logger.LogWarning(
                    "Track {Title} was submitted with incompatible tags {First} and {Second}",
                    title, conflict.First, conflict.Second);
                return new ValidationFailed($"Tags '{conflict.First}' and '{conflict.Second}' are not compatible.");
            }

            var pictureValidation = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration,
                request.PictureIntentId, request.UserId, UploadIntentPurpose.TrackPicture, cancellationToken);
            if (pictureValidation is not UploadIntent pictureIntent)
                return pictureValidation switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    Conflict error => error,
                    _ => throw new UnreachableException("The success case is handled above."),
                };

            var audioValidation = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration,
                request.AudioIntentId, request.UserId, UploadIntentPurpose.TrackAudio, cancellationToken);
            if (audioValidation is not UploadIntent audioIntent)
                return audioValidation switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    Conflict error => error,
                    _ => throw new UnreachableException("The success case is handled above."),
                };

            pictureIntent.Consume();
            audioIntent.Consume();

            var finalPictureKey = trackConfiguration.Routes.BuildOriginalPicturePath(request.UserId, pictureIntent.ObjectName);
            var finalAudioKey = trackConfiguration.Routes.BuildOriginalAudioPath(request.UserId, audioIntent.ObjectName);
            var audioProcessedFolderKey = trackConfiguration.Routes.BuildProcessedAudioPath(Guid.NewGuid().ToString());

            var trackEntity = new Track
            {
                Title = title,
                NormalizedTitle = title.ToUpperInvariant(),
                OwnerUserId = user.Id,
                Owner = user,
                IsExplicit = request.IsExplicit,
                Pictures = new TrackPictures
                {
                    OriginalName = pictureIntent.ObjectName,
                    OriginalKey = finalPictureKey,
                    SmallName = trackConfiguration.Routes.PresetSmallPicture,
                    MediumName = trackConfiguration.Routes.PresetMediumPicture,
                    LargeName = trackConfiguration.Routes.PresetLargePicture,
                    ProcessingStatus = ProcessingStatus.Pending
                },
                Audio = new TrackAudio
                {
                    OriginalName = audioIntent.ObjectName,
                    OriginalKey = finalAudioKey,
                    TranscodeStatus = ProcessingStatus.Pending
                }
            };

            trackEntity.Tags = distinctTags
                .Select(tag => new TrackTag { TrackId = trackEntity.Id, Tag = tag })
                .ToList();

            await database.Tracks.AddAsync(trackEntity, cancellationToken);

            await database.UserHasTracks.AddAsync(new UserHasTrack
            {
                UserId = request.UserId,
                TrackId = trackEntity.Id
            }, cancellationToken);

            try
            {
                await eventBus.PublishAsync(
                    new CreateTrackResourcesEvent(
                        trackEntity.Id,
                        pictureIntent.Id,
                        audioIntent.Id,
                        storageConfiguration.Bucket,
                        pictureIntent.Key,
                        finalPictureKey,
                        audioIntent.Key,
                        finalAudioKey,
                        audioProcessedFolderKey,
                        new ImageSize(
                            trackConfiguration.Routes.SmallPicturesPath,
                            trackConfiguration.PicturesSizes.SmallPictureWidth,
                            trackConfiguration.PicturesSizes.SmallPictureHeight),
                        new ImageSize(
                            trackConfiguration.Routes.MediumPicturesPath,
                            trackConfiguration.PicturesSizes.MediumPictureWidth,
                            trackConfiguration.PicturesSizes.MediumPictureHeight),
                        new ImageSize(
                            trackConfiguration.Routes.LargePicturesPath,
                            trackConfiguration.PicturesSizes.LargePictureWidth,
                            trackConfiguration.PicturesSizes.LargePictureHeight)),
                    cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish create track event for track {TrackId}", trackEntity.Id);
                return new Failure($"Failed to create track for {title}");
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                database.Tracks.Entry(trackEntity).State = EntityState.Detached;
                logger.LogWarning(exception, "Upload intent changed concurrently");
                var concurrencyError = await UploadIntentValidator.CreateConcurrencyErrorAsync(exception, cancellationToken);
                return concurrencyError switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    Conflict error => error,
                };
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to save track {Title}", title);
                return new Failure($"Failed to create track for {title}");
            }

            return TrackApplicationResponse.FromEntity(trackEntity, listensCount: 0, requestingUserId: request.UserId);
        }
    }
}
