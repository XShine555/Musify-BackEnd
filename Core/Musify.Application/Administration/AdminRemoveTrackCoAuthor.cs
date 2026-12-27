using Mediator;
using Musify.Application.Administration.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminRemoveTrackCoAuthorResult(Success, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminRemoveTrackCoAuthorCommand(long ActorUserId, Guid TrackId, long CoAuthorUserId, string Reason)
        : ICommand<AdminRemoveTrackCoAuthorResult>;

    public class AdminRemoveTrackCoAuthorCommandHandler(
        TrackCoAuthorRemover coAuthorRemover,
        AdminActivityRecorder activityRecorder)
        : ICommandHandler<AdminRemoveTrackCoAuthorCommand, AdminRemoveTrackCoAuthorResult>
    {
        public async ValueTask<AdminRemoveTrackCoAuthorResult> Handle(
            AdminRemoveTrackCoAuthorCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var coAuthor = await coAuthorRemover.FindAsync(request.TrackId, request.CoAuthorUserId, cancellationToken);
            if (coAuthor == null)
                return TrackCoAuthorRemover.CreateNotFound(request.TrackId, request.CoAuthorUserId);

            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.Track,
                coAuthor.TrackId,
                coAuthor.Track.Title,
                AdminChange.CoAuthorRemoved,
                request.Reason);

            var result = await coAuthorRemover.RemoveAsync(
                coAuthor,
                request.ActorUserId,
                isLeaving: false,
                cancellationToken);

            return result switch
            {
                Success value => value,
                NotFound error => error,
                Conflict error => error,
                Failure error => error,
            };
        }
    }
}
