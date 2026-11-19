using System.Runtime.ExceptionServices;
using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Services
{
    public sealed class UploadIntentValidator(
        IDatabase database,
        IStorageService storageService,
        TimeProvider timeProvider)
    {
        public const string NotFoundMessage = "Upload intent not found or not accessible.";

        public const string AlreadyConsumedMessage = "Upload intent has already been consumed.";

        public const string ExpiredMessage = "Upload intent has expired.";

        public const string ChangedConcurrentlyMessage = "Upload intent was changed concurrently. Try again.";

        public async Task<ErrorOr<Success>> CheckQuotaAsync(
            UploadIntentConfiguration config,
            long userId,
            long requiredBytes,
            int requiredIntentCount,
            CancellationToken cancellationToken)
        {
            var activeIntents = await database.UploadIntents
                .AsNoTracking()
                .Where(i => i.UserId == userId && i.Status == UploadIntentStatus.Issued)
                .ToListAsync(cancellationToken);

            if (activeIntents.Count + requiredIntentCount > config.MaxActiveUploadIntentsPerUser)
            {
                return Error.Validation(description: "Upload intent limit exceeded. Wait for existing uploads to complete or expire.");
            }

            var activeBytes = activeIntents.Sum(i => i.ExpectedSizeBytes ?? config.DefaultExpectedPictureSizeBytes);
            if (activeBytes + requiredBytes > config.MaxActiveUploadBytesPerUser)
            {
                return Error.Validation(description: "Upload byte quota exceeded. Wait for existing uploads to complete or expire.");
            }

            return new Success();
        }

        /// <summary>
        /// Maps a concurrency failure on an upload intent to the error matching the intent's current state,
        /// and detaches the failed entries so the scoped context stays usable.
        /// </summary>
        public static async Task<Error> CreateConcurrencyErrorAsync(
            DbUpdateConcurrencyException exception,
            CancellationToken cancellationToken)
        {
            var intentEntries = exception.Entries
                .Where(entry => entry.Entity.GetType() == typeof(UploadIntent))
                .ToList();

            if (intentEntries.Count == 0)
            {
                ExceptionDispatchInfo.Capture(exception).Throw();
            }

            Error? error = null;
            foreach (var entry in intentEntries)
            {
                var databaseValues = await entry.GetDatabaseValuesAsync(cancellationToken);
                if (error == null)
                    error = MapCurrentState(databaseValues);
            }

            foreach (var entry in exception.Entries)
            {
                entry.State = EntityState.Detached;
            }

            return error ?? Error.Conflict(description: ChangedConcurrentlyMessage);
        }

        static Error MapCurrentState(PropertyValues? databaseValues)
        {
            if (databaseValues == null)
                return Error.NotFound(description: NotFoundMessage);

            var currentStatus = databaseValues.GetValue<UploadIntentStatus>(nameof(UploadIntent.Status));
            if (currentStatus == UploadIntentStatus.Consumed)
                return Error.Conflict(description: AlreadyConsumedMessage);

            if (currentStatus == UploadIntentStatus.Expired)
                return Error.Validation(description: ExpiredMessage);

            return Error.Conflict(description: ChangedConcurrentlyMessage);
        }

        public async Task<ErrorOr<UploadIntent>> ValidateAndLoadAsync(
            UploadIntentConfiguration config,
            Guid intentId,
            long userId,
            UploadIntentPurpose expectedPurpose,
            CancellationToken cancellationToken)
        {
            var intent = await database.UploadIntents
                .FirstOrDefaultAsync(i => i.Id == intentId, cancellationToken);

            if (intent == null || intent.UserId != userId)
            {
                return Error.NotFound(description: NotFoundMessage);
            }

            if (intent.Purpose != expectedPurpose)
            {
                return Error.Validation(description: $"The upload intent is not valid for {expectedPurpose}.");
            }

            if (intent.IsConsumed)
                return Error.Conflict(description: AlreadyConsumedMessage);

            if (intent.IsExpiredAt(timeProvider.GetUtcNow().UtcDateTime))
                return Error.Validation(description: ExpiredMessage);

            var metadata = await storageService.HeadObjectAsync(intent.Bucket, intent.Key, cancellationToken);
            if (metadata == null)
            {
                return Error.NotFound(description: "Uploaded object not found in storage. Upload the file first.");
            }

            if (metadata.ContentLength > config.MaxUploadBytes)
            {
                return Error.Validation(description: $"Uploaded file exceeds the maximum allowed size of {config.MaxUploadBytes} bytes.");
            }

            return intent;
        }
    }
}
