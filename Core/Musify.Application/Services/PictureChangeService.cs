using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Services
{
    public union PictureChangeResult(Success, NotFound, ValidationFailed, Conflict, Failure);

    /// <summary>
    /// Replaces the picture of a resource with an uploaded one: consumes the upload intent, publishes the event
    /// that starts the processing and saves every pending change of the scoped database.
    /// </summary>
    public class PictureChangeService(
        IDatabase database,
        IEventBus eventBus,
        UploadIntentValidator uploadIntentValidator,
        UploadIntentConfiguration uploadIntentConfiguration,
        ILogger<PictureChangeService> logger)
    {
        /// <param name="resource">The entity and its id, such as "track 1f0e...", for logs and errors.</param>
        /// <param name="createEvent">
        /// Returns the event that starts the processing. The resource keeps its current picture until the worker has
        /// processed the new one, so a failure never loses it.
        /// </param>
        public async Task<PictureChangeResult> ChangeAsync<TEvent>(
            long userId,
            Guid imageIntentId,
            UploadIntentPurpose purpose,
            string resource,
            Func<UploadIntent, TEvent> createEvent,
            CancellationToken cancellationToken)
            where TEvent : class
        {
            var validation = await uploadIntentValidator.ValidateAndLoadAsync(
                uploadIntentConfiguration,
                imageIntentId,
                userId,
                purpose,
                cancellationToken);
            if (validation is not UploadIntent pictureIntent)
                return validation switch
                {
                    NotFound error => error,
                    ValidationFailed error => error,
                    Conflict error => error,
                    _ => throw new UnreachableException("The success case is handled above."),
                };

            pictureIntent.Consume();
            var pictureEvent = createEvent(pictureIntent);

            try
            {
                await eventBus.PublishAsync(pictureEvent, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to publish the picture change of {Resource}", resource);
                return new Failure($"Failed to change picture of {resource}");
            }

            try
            {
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
                logger.LogError(exception, "Failed to change picture of {Resource}", resource);
                return new Failure($"Failed to change picture of {resource}");
            }

            logger.LogInformation("Changed picture of {Resource}", resource);
            return new Success();
        }
    }
}
