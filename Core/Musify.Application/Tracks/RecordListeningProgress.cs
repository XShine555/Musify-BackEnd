using Mediator;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;

namespace Musify.Application.Tracks
{
    public union RecordListeningProgressResult(Success, NotFound, ValidationFailed) : IAppResult<Success>;

    public record RecordListeningProgressCommand(
        long UserId,
        Guid ListenId,
        double PlayedSeconds)
        : ICommand<RecordListeningProgressResult>;

    public class RecordListeningProgressCommandHandler(IDatabase database, TimeProvider timeProvider)
        : ICommandHandler<RecordListeningProgressCommand, RecordListeningProgressResult>
    {
        public async ValueTask<RecordListeningProgressResult> Handle(RecordListeningProgressCommand request, CancellationToken cancellationToken)
        {
            if (!double.IsFinite(request.PlayedSeconds) || request.PlayedSeconds < 0)
            {
                return new ValidationFailed("playedSeconds must be a non-negative number.");
            }

            var listen = await database.ListeningHistories
                .Include(l => l.Track)
                .SingleOrDefaultAsync(l => l.Id == request.ListenId && l.UserId == request.UserId, cancellationToken);

            if (listen == null)
                return new NotFound($"Listening record {request.ListenId} not found for user {request.UserId}");

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var durationCap = listen.Track.DurationSeconds + ListeningRules.DurationToleranceSeconds;
            var clockCap = (now - listen.ListenedAt).TotalSeconds + ListeningRules.ClockToleranceSeconds;
            var accepted = Math.Min(request.PlayedSeconds, Math.Min(durationCap, clockCap));

            listen.PlayedSeconds = Math.Max(listen.PlayedSeconds ?? 0, accepted);
            listen.LastProgressAt = now;
            listen.IsCounted = listen.IsCounted
                || listen.PlayedSeconds >= ListeningRules.CountedThreshold(listen.Track.DurationSeconds);

            await database.SaveChangesAsync(cancellationToken);

            return new Success();
        }
    }
}
