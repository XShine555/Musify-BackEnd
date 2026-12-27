using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;

namespace Musify.Application.Tracks
{
    public record DeleteStaleUncountedListensCommand : ICommand<int>;

    public class DeleteStaleUncountedListensCommandHandler(
        IDatabase database,
        ILogger<DeleteStaleUncountedListensCommandHandler> logger,
        TimeProvider timeProvider)
        : ICommandHandler<DeleteStaleUncountedListensCommand, int>
    {
        public async ValueTask<int> Handle(DeleteStaleUncountedListensCommand request, CancellationToken cancellationToken)
        {
            var cutoff = timeProvider.GetUtcNow().UtcDateTime.AddDays(-ListeningRules.UncountedRetentionDays);

            var deletedCount = await database.ListeningHistories
                .Where(l => !l.IsCounted && l.ListenedAt < cutoff)
                .ExecuteDeleteAsync(cancellationToken);

            if (deletedCount > 0)
                logger.LogInformation("Deleted {Count} uncounted listens older than {Days} days", deletedCount, ListeningRules.UncountedRetentionDays);

            return deletedCount;
        }
    }
}
