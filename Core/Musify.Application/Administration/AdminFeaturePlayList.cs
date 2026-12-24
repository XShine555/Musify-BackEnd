using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminFeaturePlayListResult(Success, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminFeaturePlayListCommand(long ActorUserId, Guid PlayListId, bool IsFeatured, string Reason)
        : ICommand<AdminFeaturePlayListResult>;

    public class AdminFeaturePlayListCommandHandler(
        IDatabase database,
        AdminActivityRecorder activityRecorder,
        TimeProvider timeProvider,
        ILogger<AdminFeaturePlayListCommandHandler> logger)
        : ICommandHandler<AdminFeaturePlayListCommand, AdminFeaturePlayListResult>
    {
        public async ValueTask<AdminFeaturePlayListResult> Handle(
            AdminFeaturePlayListCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var playList = await database.PlayLists
                .SingleOrDefaultAsync(item => item.Id == request.PlayListId, cancellationToken);
            if (playList == null)
            {
                logger.LogInformation("Playlist {PlayListId} not found", request.PlayListId);
                return new NotFound($"Playlist {request.PlayListId} not found");
            }

            if (playList.LifeCycleStatus == LifeCycleStatus.Removing)
            {
                logger.LogInformation("Playlist {PlayListId} is being removed and cannot be changed", request.PlayListId);
                return new Conflict($"Playlist {request.PlayListId} is being removed");
            }

            if (request.IsFeatured && playList.Visibility != PlaylistVisibility.Public)
            {
                logger.LogInformation("Playlist {PlayListId} is private and cannot be featured", request.PlayListId);
                return new ValidationFailed($"Playlist {request.PlayListId} is private. Only a public playlist can be featured.");
            }

            if (playList.FeaturedAt.HasValue == request.IsFeatured)
                return new Success();

            // Home shows one playlist, so the new one takes the place of the current one.
            var featuredPlayLists = await database.PlayLists
                .Where(item => item.FeaturedAt.HasValue)
                .ToListAsync(cancellationToken);
            foreach (var featuredPlayList in featuredPlayLists)
                featuredPlayList.FeaturedAt = null;

            playList.FeaturedAt = request.IsFeatured ? timeProvider.GetUtcNow().UtcDateTime : null;
            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.PlayList,
                playList.Id,
                playList.Name,
                AdminChange.Updated,
                request.Reason);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to change whether playlist {PlayListId} is featured", playList.Id);
                return new Failure($"Failed to change whether playlist {playList.Id} is featured");
            }

            logger.LogInformation(
                "Administrator {ActorUserId} set featured to {IsFeatured} on playlist {PlayListId}",
                request.ActorUserId,
                request.IsFeatured,
                playList.Id);

            return new Success();
        }
    }
}
