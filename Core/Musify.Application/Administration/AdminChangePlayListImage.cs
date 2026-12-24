using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminChangePlayListImageResult(Success, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminChangePlayListImageCommand(long ActorUserId, Guid PlayListId, Guid ImageIntentId, string Reason)
        : ICommand<AdminChangePlayListImageResult>;

    public class AdminChangePlayListImageCommandHandler(
        IDatabase database,
        PlayListPictureService pictureService,
        AdminActivityRecorder activityRecorder,
        ILogger<AdminChangePlayListImageCommandHandler> logger)
        : ICommandHandler<AdminChangePlayListImageCommand, AdminChangePlayListImageResult>
    {
        public async ValueTask<AdminChangePlayListImageResult> Handle(
            AdminChangePlayListImageCommand request,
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

            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.PlayList,
                playList.Id,
                playList.Name,
                AdminChange.Updated,
                request.Reason);

            var change = await pictureService.ChangeAsync(
                playList,
                request.ActorUserId,
                request.ImageIntentId,
                cancellationToken);
            return change switch
            {
                Success success => success,
                NotFound error => error,
                Conflict error => error,
                ValidationFailed error => error,
                Failure error => error,
            };
        }
    }
}
