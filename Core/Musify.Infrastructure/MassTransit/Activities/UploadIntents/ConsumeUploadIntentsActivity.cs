using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Logs;

namespace Musify.Infrastructure.MassTransit.Activities.UploadIntents
{
    class ConsumeUploadIntentsActivity(
        IDatabase database,
        ILogger<ConsumeUploadIntentsActivity> logger,
        TimeProvider timeProvider)
        : IActivity<ConsumeUploadIntentsArguments, ConsumeUploadIntentsLog>
    {
        public const string ExecuteEndpointName = "consume-upload-intents";

        public async Task<ExecutionResult> Execute(ExecuteContext<ConsumeUploadIntentsArguments> executeContext)
        {
            var requestedIds = executeContext.Arguments.IntentIds;
            ArgumentNullException.ThrowIfNull(requestedIds);

            var intentIds = requestedIds.Distinct().ToArray();
            if (intentIds.Length == 0 || intentIds.Contains(Guid.Empty))
            {
                throw new ArgumentException("At least one valid upload intent ID is required.");
            }

            var intents = await database.UploadIntents
                .Where(i => intentIds.Contains(i.Id))
                .ToListAsync(executeContext.CancellationToken);

            if (intents.Count != intentIds.Length)
            {
                throw new InvalidOperationException("One or more upload intents were not found.");
            }

            // Command handlers normally mark the intents as consumed synchronously. Every intent handled by
            // this workflow is logged, so compensation restores them regardless of who consumed them first.
            foreach (var intent in intents)
            {
                if (intent.Status == UploadIntentStatus.Issued)
                    intent.Consume();
            }

            await database.SaveChangesAsync(executeContext.CancellationToken);

            logger.LogInformation("Marked {Count} upload intent(s) as consumed", intents.Count);

            return executeContext.Completed(new ConsumeUploadIntentsLog(intents.Select(intent => intent.Id).ToArray()));
        }

        public async Task<CompensationResult> Compensate(CompensateContext<ConsumeUploadIntentsLog> compensateContext)
        {
            try
            {
                var intentIds = compensateContext.Log.IntentIds;

                var intents = await database.UploadIntents
                    .Where(i => intentIds.Contains(i.Id))
                    .ToListAsync(compensateContext.CancellationToken);

                foreach (var intent in intents)
                {
                    if (intent.Status == UploadIntentStatus.Consumed)
                        intent.RestoreAfterFailedConsumption(timeProvider.GetUtcNow().UtcDateTime);
                }

                await database.SaveChangesAsync(compensateContext.CancellationToken);

                logger.LogInformation("Compensated consumption of {Count} upload intent(s)", intents.Count);

                return compensateContext.Compensated();
            }
            catch (Exception exception) when (!compensateContext.CancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to compensate upload intent consumption");
                return compensateContext.Failed(exception);
            }
        }
    }
}
