using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Uploads;

namespace Musify.Application.Services
{
    public union UploadProcessingStartResult(Success, NotFound, ValidationFailed, Conflict, Failure);

    /// <summary>
    /// Accepts uploaded files: consumes their upload intents, publishes the event that starts the processing and saves
    /// every pending change of the scoped database.
    /// </summary>
    public class UploadProcessingStarter(
        IDatabase database,
        IEventBus eventBus,
        UploadIntentValidator uploadIntentValidator,
        UploadIntentConfiguration uploadIntentConfiguration,
        ILogger<UploadProcessingStarter> logger)
    {
        /// <param name="action">What the files are for, such as "change picture of track 1f0e...", for logs and errors.</param>
        /// <param name="createEvent">
        /// Applies the changes that need the files and returns the event that starts the processing. It receives the
        /// intents in the order of <paramref name="uploads"/>, and only runs when all of them are valid.
        /// </param>
        public async Task<UploadProcessingStartResult> StartAsync<TEvent>(
            long userId,
            IReadOnlyList<ExpectedUpload> uploads,
            string action,
            Func<IReadOnlyList<UploadIntent>, TEvent> createEvent,
            CancellationToken cancellationToken)
            where TEvent : class
        {
            var intents = new List<UploadIntent>();
            foreach (var upload in uploads)
            {
                var validation = await uploadIntentValidator.ValidateAndLoadAsync(
                    uploadIntentConfiguration,
                    upload.IntentId,
                    userId,
                    upload.Purpose,
                    cancellationToken);
                if (validation is not UploadIntent intent)
                    return validation switch
                    {
                        NotFound error => error,
                        ValidationFailed error => error,
                        Conflict error => error,
                        _ => throw new UnreachableException("The success case is handled above."),
                    };

                intents.Add(intent);
            }

            foreach (var intent in intents)
                intent.Consume();

            var processingEvent = createEvent(intents);

            try
            {
                await eventBus.PublishAsync(processingEvent, cancellationToken);
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                logger.LogWarning(exception, "Upload intent changed concurrently");
                var concurrencyError = await UploadIntentValidator.CreateConcurrencyErrorAsync(exception, cancellationToken);
                return concurrencyError switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    Conflict error => error,
                };
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to {Action}", action);
                return new Failure($"Failed to {action}");
            }

            logger.LogInformation("Accepted the uploads to {Action}", action);
            return new Success();
        }
    }
}
