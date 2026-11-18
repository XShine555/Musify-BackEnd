using ErrorOr;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public record ChangeTrackCommand(
        long UserId,
        Guid TrackId,
        string Title,
        IReadOnlyCollection<Genre> Tags)
        : ICommand<ErrorOr<TrackApplicationResponse>>;

    public class ChangeTrackCommandHandler(
        IDatabase database,
        ILogger<ChangeTrackCommandHandler> logger)
        : ICommandHandler<ChangeTrackCommand, ErrorOr<TrackApplicationResponse>>
    {
        public async ValueTask<ErrorOr<TrackApplicationResponse>> Handle(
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
                return Error.NotFound();
            }

            if (track.OwnerUserId != request.UserId)
            {
                logger.LogWarning("User {UserId} unauthorized to change track {TrackId}", request.UserId, request.TrackId);
                return Error.Forbidden();
            }

            if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200)
            {
                return Error.Validation(description: "A title of up to 200 characters is required.");
            }

            if (request.Tags == null || request.Tags.Any(tag => !Enum.IsDefined(tag)))
            {
                return Error.Validation(description: "Valid genres are required.");
            }

            var tags = request.Tags.Distinct().ToList();
            if (tags.Count == 0)
                return Error.Validation(description: "At least one tag is required.");

            var conflicts = GenreCompatibility.FindConflicts(tags);
            if (conflicts.Count > 0)
            {
                var conflict = conflicts.First();
                return Error.Validation(description: $"Tags '{conflict.First}' and '{conflict.Second}' are not compatible.");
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
                return Error.Failure(description: $"Failed to change track {track.Id}");
            }

            return await TrackResponseLoader.LoadAsync(database, track, cancellationToken);
        }
    }
}
