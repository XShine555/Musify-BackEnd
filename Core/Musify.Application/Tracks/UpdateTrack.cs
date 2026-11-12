using ErrorOr;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public record UpdateTrackCommand(
        long UserId,
        Guid TrackId,
        string NewTitle,
        IReadOnlyCollection<Genre> NewTags,
        Guid? NewPictureIntentId)
        : ICommand<ErrorOr<TrackApplicationResponse>>;

    public class UpdateTrackCommandHandler(
        IDatabase database,
        IEventBus eventBus,
        UploadIntentValidator uploadIntentValidator,
        ILogger<UpdateTrackCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration)
        : ICommandHandler<UpdateTrackCommand, ErrorOr<TrackApplicationResponse>>
    {
        public async ValueTask<ErrorOr<TrackApplicationResponse>> Handle(
            UpdateTrackCommand request,
            CancellationToken cancellationToken)
        {
            var track = await database.Tracks
                .Include(item => item.Owner)
                .Include(item => item.Tags)
                .SingleOrDefaultAsync(item => item.Id == request.TrackId, cancellationToken);
            if (track == null)
            {
                logger.LogInformation("Track {TrackId} not found", request.TrackId);
                return Error.NotFound();
            }

            if (track.OwnerUserId != request.UserId)
            {
                logger.LogWarning("User {UserId} unauthorized to update track {TrackId}", request.UserId, request.TrackId);
                return Error.Unauthorized();
            }

            if (string.IsNullOrWhiteSpace(request.NewTitle) || request.NewTitle.Trim().Length > 200)
                return Error.Validation(description: "A title of up to 200 characters is required.");

            if (request.NewTags == null || request.NewTags.Any(tag => !Enum.IsDefined(tag)))
                return Error.Validation(description: "Valid genres are required.");

            var tags = request.NewTags.Distinct().ToList();
            if (tags.Count == 0)
                return Error.Validation(description: "At least one tag is required.");

            var conflicts = GenreCompatibility.FindConflicts(tags);
            if (conflicts.Count > 0)
            {
                var conflict = conflicts.First();
                return Error.Validation(description: $"Tags '{conflict.First}' and '{conflict.Second}' are not compatible.");
            }

            UploadIntent? pictureIntent = null;
            if (request.NewPictureIntentId.HasValue)
            {
                var validation = await uploadIntentValidator.ValidateAndLoadAsync(
                    uploadIntentConfiguration,
                    request.NewPictureIntentId.Value,
                    request.UserId,
                    cancellationToken);
                if (validation.IsError)
                    return validation.Errors;

                pictureIntent = validation.Value;
                if (pictureIntent.Purpose != UploadIntentPurpose.TrackPicture)
                    return Error.Validation(description: "The upload intent is not for a track picture.");
            }

            var title = request.NewTitle.Trim();
            track.Title = title;
            track.NormalizedTitle = title.ToUpperInvariant();
            database.TrackTags.RemoveRange(track.Tags);
            track.Tags.Clear();
            foreach (var tag in tags)
            {
                var trackTag = new TrackTag { TrackId = track.Id, Tag = tag };
                await database.TrackTags.AddAsync(trackTag, cancellationToken);
            }

            if (pictureIntent != null)
            {
                var finalPictureKey = trackConfiguration.Routes.BuildOriginalPicturePath(
                    track.OwnerUserId,
                    pictureIntent.ObjectName);

                try
                {
                    await eventBus.PublishAsync(
                        new UpdateTrackPictureSourceEvent(
                            track.Id,
                            pictureIntent.Id,
                            storageConfiguration.Bucket,
                            pictureIntent.Key,
                            finalPictureKey,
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
                    logger.LogError(exception, "Failed to publish track picture update for track {TrackId}", track.Id);
                    return Error.Failure(description: $"Failed to update track {track.Id}");
                }
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to update track {TrackId}", track.Id);
                return Error.Failure(description: $"Failed to update track {track.Id}");
            }

            var listensCount = await database.ListeningHistories
                .CountAsync(listen => listen.TrackId == track.Id && listen.IsCounted, cancellationToken);
            return TrackApplicationResponse.FromEntity(track, listensCount);
        }
    }
}
