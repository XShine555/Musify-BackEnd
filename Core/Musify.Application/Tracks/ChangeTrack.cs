using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union ChangeTrackResult(TrackApplicationResponse, NotFound, Forbidden, ValidationFailed, Failure) : IAppResult<TrackApplicationResponse>;

    public record ChangeTrackCommand(
        long UserId,
        Guid TrackId,
        string Title,
        IReadOnlyCollection<Genre> Tags)
        : ICommand<ChangeTrackResult>;

    public class ChangeTrackCommandHandler(
        IDatabase database,
        ILogger<ChangeTrackCommandHandler> logger)
        : ICommandHandler<ChangeTrackCommand, ChangeTrackResult>
    {
        public async ValueTask<ChangeTrackResult> Handle(
            ChangeTrackCommand request,
            CancellationToken cancellationToken)
        {
            var track = await database.Tracks
                .Include(item => item.Owner)
                .Include(item => item.Tags)
                .SingleOrDefaultAsync(item => item.Id == request.TrackId, cancellationToken);
            if (track == null)
            {
                logger.LogInformation("Track {TrackId} not found", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }

            if (track.OwnerUserId != request.UserId)
            {
                logger.LogWarning("User {UserId} unauthorized to change track {TrackId}", request.UserId, request.TrackId);
                return new Forbidden($"User {request.UserId} is not the owner of track {request.TrackId}");
            }

            if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200)
            {
                return new ValidationFailed("A title of up to 200 characters is required.");
            }

            if (request.Tags == null || request.Tags.Any(tag => !Enum.IsDefined(tag)))
            {
                return new ValidationFailed("Valid genres are required.");
            }

            var tags = request.Tags.Distinct().ToList();
            if (tags.Count == 0)
                return new ValidationFailed("At least one tag is required.");

            var conflicts = GenreCompatibility.FindConflicts(tags);
            if (conflicts.Count > 0)
            {
                var conflict = conflicts.First();
                return new ValidationFailed($"Tags '{conflict.First}' and '{conflict.Second}' are not compatible.");
            }

            var title = request.Title.Trim();
            track.Title = title;
            track.NormalizedTitle = title.ToUpperInvariant();
            database.TrackTags.RemoveRange(track.Tags);
            track.Tags.Clear();
            foreach (var tag in tags)
            {
                var trackTag = new TrackTag { TrackId = track.Id, Tag = tag };
                await database.TrackTags.AddAsync(trackTag, cancellationToken);
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change track {TrackId}", track.Id);
                return new Failure($"Failed to change track {track.Id}");
            }

            return await TrackResponseLoader.LoadAsync(database, track, cancellationToken);
        }
    }
}
