using Mediator;
using Musify.Application.Administration.Services;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Administration
{
    public union AdminRemovePlayListCoAuthorResult(Success, NotFound, Conflict, ValidationFailed, Failure);

    public record AdminRemovePlayListCoAuthorCommand(
        long ActorUserId,
        Guid PlayListId,
        long CoAuthorUserId,
        string Reason)
        : ICommand<AdminRemovePlayListCoAuthorResult>;

    public class AdminRemovePlayListCoAuthorCommandHandler(
        PlayListCoAuthorRemover coAuthorRemover,
        AdminActivityRecorder activityRecorder)
        : ICommandHandler<AdminRemovePlayListCoAuthorCommand, AdminRemovePlayListCoAuthorResult>
    {
        public async ValueTask<AdminRemovePlayListCoAuthorResult> Handle(
            AdminRemovePlayListCoAuthorCommand request,
            CancellationToken cancellationToken)
        {
            var reasonError = AdminReason.Validate(request.Reason);
            if (reasonError != null)
                return reasonError;

            var coAuthor = await coAuthorRemover.FindAsync(request.PlayListId, request.CoAuthorUserId, cancellationToken);
            if (coAuthor == null)
                return PlayListCoAuthorRemover.CreateNotFound(request.PlayListId, request.CoAuthorUserId);

            activityRecorder.Record(
                request.ActorUserId,
                AdminResourceKind.PlayList,
                coAuthor.PlayListId,
                coAuthor.PlayList.Name,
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
