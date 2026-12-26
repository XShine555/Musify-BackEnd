using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Responses;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminChangeTrackResult(AdminTrackApplicationResponse, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminChangeTrackCommand(
        long ActorUserId,
        Guid TrackId,
        long OwnerUserId,
        string Title,
        IReadOnlyCollection<Genre> Tags,
        bool? IsExplicit,
        string Reason)
        : ICommand<AdminChangeTrackResult>;

    public class AdminChangeTrackCommandHandler(
        IDatabase database,
        AdminActivityRecorder activityRecorder,
        ILogger<AdminChangeTrackCommandHandler> logger)
        : ICommandHandler<AdminChangeTrackCommand, AdminChangeTrackResult>
    {
        public async ValueTask<AdminChangeTrackResult> Handle(
            AdminChangeTrackCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var trackError = TrackChangeService.Validate(request.Title, request.Tags);
            if (trackError != null)
                return trackError;

            var track = await database.Tracks
                .Include(item => item.Owner)
                .Include(item => item.Tags)
                .Include(item => item.CoAuthors)
                .ThenInclude(coAuthor => coAuthor.User)
                .SingleOrDefaultAsync(item => item.Id == request.TrackId, cancellationToken);
            if (track == null)
            {
                logger.LogInformation("Track {TrackId} not found", request.TrackId);
                return new NotFound($"Track {request.TrackId} not found");
            }

            if (track.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Track {TrackId} is being removed and cannot be changed", request.TrackId);
                return new Conflict($"Track {request.TrackId} is being removed");
            }

            var owner = await database.Users
                .SingleOrDefaultAsync(user => user.Id == request.OwnerUserId, cancellationToken);
            if (owner == null)
            {
                logger.LogInformation("User {UserId} not found", request.OwnerUserId);
                return new NotFound($"User {request.OwnerUserId} not found");
            }

            var ownerChanged = track.OwnerUserId != owner.Id;
            if (ownerChanged)
                await TransferOwnerAsync(track, owner, cancellationToken);

            await TrackChangeService.ApplyAsync(database, track, request.Title, request.Tags, cancellationToken);
            if (request.IsExplicit.HasValue)
                track.IsExplicit = request.IsExplicit.Value;

            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.Track,
                track.Id,
                track.Title,
                AdminChange.Updated,
                request.Reason);
            if (ownerChanged)
            {
                activityRecorder.Record(
                    request.ActorUserId,
                    AdminResourceKind.Track,
                    track.Id,
                    track.Title,
                    AdminChange.OwnerTransferred,
                    request.Reason);
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException
                || database.IsUniqueConstraintViolation(exception))
            {
                logger.LogInformation("Track {TrackId} was changed by another request", track.Id);
                return new Conflict($"Track {track.Id} was changed by another request. Try again.");
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change track {TrackId} as administrator", track.Id);
                return new Failure($"Failed to change track {track.Id}");
            }

            logger.LogInformation(
                "Administrator {ActorUserId} changed track {TrackId}",
                request.ActorUserId,
                track.Id);

            return AdminTrackApplicationResponse.FromEntity(track);
        }

        async Task TransferOwnerAsync(Track track, User owner, CancellationToken cancellationToken)
        {
            track.OwnerUserId = owner.Id;
            track.Owner = owner;

            // The new owner is never stored as a co-author, so any row of theirs (accepted or pending) is dropped.
            var transferredCoAuthors = track.CoAuthors
                .Where(coAuthor => coAuthor.UserId == owner.Id)
                .ToList();
            database.TrackCoAuthors.RemoveRange(transferredCoAuthors);
            foreach (var coAuthor in transferredCoAuthors)
                track.CoAuthors.Remove(coAuthor);

            // An owner always has the track in their library, like the uploader does. The previous owner keeps theirs.
            var hasLibraryEntry = await database.UserHasTracks
                .AnyAsync(item => item.UserId == owner.Id && item.TrackId == track.Id, cancellationToken);
            if (!hasLibraryEntry)
            {
                await database.UserHasTracks.AddAsync(
                    new UserHasTrack { UserId = owner.Id, TrackId = track.Id },
                    cancellationToken);
            }
        }
    }
}
