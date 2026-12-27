using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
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
        bool IsExplicit)
        : ICommand<CreateTrackResult>;

    public class CreateTrackCommandHandler(
        IDatabase database,
        UploadProcessingStarter uploadProcessingStarter,
        ILogger<CreateTrackCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration)
        : ICommandHandler<CreateTrackCommand, CreateTrackResult>
    {
        public async ValueTask<CreateTrackResult> Handle(CreateTrackCommand request, CancellationToken cancellationToken)
        {
            var user = await database.Users
                .SingleOrDefaultAsync(item => item.Id == request.UserId, cancellationToken);
            if (user == null)
            {
                logger.LogWarning("User {UserId} not found", request.UserId);
                return new NotFound($"User {request.UserId} not found");
            }

            var validationError = TrackChangeService.Validate(request.Title, request.Tags);
            if (validationError != null)
                return validationError;

            if (request.PictureIntentId == request.AudioIntentId)
            {
                logger.LogWarning("User {UserId} submitted the same upload intent for picture and audio", request.UserId);
                return new ValidationFailed("Picture and audio must use different upload intents.");
            }

            var track = CreateTrack(request, user);

            var result = await uploadProcessingStarter.StartAsync(
                request.UserId,
                [
                    new ExpectedUpload(request.PictureIntentId, UploadIntentPurpose.TrackPicture),
                    new ExpectedUpload(request.AudioIntentId, UploadIntentPurpose.TrackAudio)
                ],
                $"create track {track.Id} for user {request.UserId}",
                intents => AddTrack(track, pictureIntent: intents[0], audioIntent: intents[1]),
                cancellationToken);

            return result switch
            {
                Success => TrackApplicationResponse.FromEntity(track, listensCount: 0, requestingUserId: request.UserId),
                NotFound error => error,
                ValidationFailed error => error,
                Conflict error => error,
                Failure error => error,
            };
        }

        static Track CreateTrack(CreateTrackCommand request, User owner)
        {
            var title = request.Title.Trim();
            var track = new Track
            {
                Title = title,
                NormalizedTitle = title.ToUpperInvariant(),
                OwnerUserId = owner.Id,
                Owner = owner,
                IsExplicit = request.IsExplicit
            };
            track.Tags = request.Tags
                .Distinct()
                .Select(tag => new TrackTag { TrackId = track.Id, Tag = tag })
                .ToList();

            return track;
        }

        CreateTrackResourcesEvent AddTrack(Track track, UploadIntent pictureIntent, UploadIntent audioIntent)
        {
            var routes = trackConfiguration.Routes;
            var pictureKey = routes.BuildOriginalPicturePath(track.OwnerUserId, pictureIntent.ObjectName);
            var audioKey = routes.BuildOriginalAudioPath(track.OwnerUserId, audioIntent.ObjectName);
            var processedAudioFolderKey = routes.BuildProcessedAudioPath(Guid.NewGuid().ToString());
            var images = routes.BuildImageSizes(trackConfiguration.PicturesSizes);

            track.Pictures = new TrackPictures
            {
                OriginalName = pictureIntent.ObjectName,
                OriginalKey = pictureKey,
                SmallName = routes.PresetSmallPicture,
                MediumName = routes.PresetMediumPicture,
                LargeName = routes.PresetLargePicture,
                ProcessingStatus = ProcessingStatus.Pending
            };
            track.Audio = new TrackAudio
            {
                OriginalName = audioIntent.ObjectName,
                OriginalKey = audioKey,
                TranscodeStatus = ProcessingStatus.Pending
            };

            database.Tracks.Add(track);
            database.UserHasTracks.Add(new UserHasTrack
            {
                UserId = track.OwnerUserId,
                TrackId = track.Id
            });

            return new CreateTrackResourcesEvent(
                track.Id,
                pictureIntent.Id,
                audioIntent.Id,
                storageConfiguration.Bucket,
                pictureIntent.Key,
                pictureKey,
                audioIntent.Key,
                audioKey,
                processedAudioFolderKey,
                images.Small,
                images.Medium,
                images.Large);
        }
    }
}
