using Mediator;
using Microsoft.Extensions.Logging;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.ValueObjects;

namespace Musify.Application.PlayLists
{
    public union RemovePlayListCoAuthorResult(Success, NotFound, Forbidden, Conflict, Failure);

    public record RemovePlayListCoAuthorCommand(long UserId, Guid PlayListId, long CoAuthorUserId)
        : ICommand<RemovePlayListCoAuthorResult>;

    public class RemovePlayListCoAuthorCommandHandler(
        PlayListCoAuthorRemover coAuthorRemover,
        ILogger<RemovePlayListCoAuthorCommandHandler> logger)
        : ICommandHandler<RemovePlayListCoAuthorCommand, RemovePlayListCoAuthorResult>
    {
        public async ValueTask<RemovePlayListCoAuthorResult> Handle(
            RemovePlayListCoAuthorCommand request,
            CancellationToken cancellationToken)
        {
            var coAuthor = await coAuthorRemover.FindAsync(request.PlayListId, request.CoAuthorUserId, cancellationToken);
            if (coAuthor == null)
                return PlayListCoAuthorRemover.CreateNotFound(request.PlayListId, request.CoAuthorUserId);

            var isOwner = PlayListAccess.IsOwner(coAuthor.PlayList, request.UserId);
            var isLeaving = request.UserId == request.CoAuthorUserId && coAuthor.Status == CoAuthorStatus.Accepted;
            if (!isOwner && !isLeaving)
            {
                logger.LogWarning(
                    "User {UserId} unauthorized to remove co-author {CoAuthorUserId} of playlist {PlayListId}",
                    request.UserId,
                    request.CoAuthorUserId,
                    request.PlayListId);
                return new Forbidden(
                    $"User {request.UserId} cannot remove user {request.CoAuthorUserId} from playlist {request.PlayListId}");
            }

            var result = await coAuthorRemover.RemoveAsync(coAuthor, request.UserId, isLeaving, cancellationToken);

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
