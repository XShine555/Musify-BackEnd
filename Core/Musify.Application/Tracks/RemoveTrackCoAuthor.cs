using Mediator;
using Microsoft.Extensions.Logging;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union RemoveTrackCoAuthorResult(Success, NotFound, Forbidden, Conflict, Failure);

    public record RemoveTrackCoAuthorCommand(long UserId, Guid TrackId, long CoAuthorUserId)
        : ICommand<RemoveTrackCoAuthorResult>;

    public class RemoveTrackCoAuthorCommandHandler(
        TrackCoAuthorRemover coAuthorRemover,
        ILogger<RemoveTrackCoAuthorCommandHandler> logger)
        : ICommandHandler<RemoveTrackCoAuthorCommand, RemoveTrackCoAuthorResult>
    {
        public async ValueTask<RemoveTrackCoAuthorResult> Handle(
            RemoveTrackCoAuthorCommand request,
            CancellationToken cancellationToken)
        {
            var coAuthor = await coAuthorRemover.FindAsync(request.TrackId, request.CoAuthorUserId, cancellationToken);
            if (coAuthor == null)
                return TrackCoAuthorRemover.CreateNotFound(request.TrackId, request.CoAuthorUserId);

            var isOwner = TrackAccess.IsOwner(coAuthor.Track, request.UserId);
            var isLeaving = request.UserId == request.CoAuthorUserId && coAuthor.Status == CoAuthorStatus.Accepted;
            if (!isOwner && !isLeaving)
            {
                logger.LogWarning(
                    "User {UserId} unauthorized to remove co-author {CoAuthorUserId} of track {TrackId}",
                    request.UserId,
                    request.CoAuthorUserId,
                    request.TrackId);
                return new Forbidden(
                    $"User {request.UserId} cannot remove user {request.CoAuthorUserId} from track {request.TrackId}");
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
