using System.Runtime.ExceptionServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Services
{
    public union UploadIntentQuotaResult(Success, ValidationFailed);

    public union UploadIntentValidationResult(UploadIntent, NotFound, ValidationFailed, Conflict);

    public union UploadIntentConcurrencyResult(NotFound, ValidationFailed, Conflict);

    public sealed class UploadIntentValidator(
        IDatabase database,
        IStorageService storageService,
        TimeProvider timeProvider)
    {
        public const string NotFoundMessage = "Upload intent not found or not accessible.";

        public const string AlreadyConsumedMessage = "Upload intent has already been consumed.";

        public const string ExpiredMessage = "Upload intent has expired.";

        public const string ChangedConcurrentlyMessage = "Upload intent was changed concurrently. Try again.";

        public async Task<UploadIntentQuotaResult> CheckQuotaAsync(
            UploadIntentConfiguration config,
            long userId,
            long requiredBytes,
            int requiredIntentCount,
            CancellationToken cancellationToken)
        {
            // Only intents whose URL can still start an upload count. Otherwise a few failed uploads would block
            // the user until the intents expire, which takes much longer.
            var oldestActiveCreation = timeProvider.GetUtcNow().UtcDateTime.AddSeconds(-config.UploadUrlExpiresInSeconds);
            var activeIntents = await database.UploadIntents
                .AsNoTracking()
                .Where(i => i.UserId == userId
                    && i.Status == UploadIntentStatus.Issued
                    && i.CreatedAt > oldestActiveCreation)
                .ToListAsync(cancellationToken);

            if (activeIntents.Count + requiredIntentCount > config.MaxActiveUploadIntentsPerUser)
            {
                return new ValidationFailed("Upload intent limit exceeded. Wait for existing uploads to complete or expire.");
            }

            var activeBytes = activeIntents.Sum(i => i.ExpectedSizeBytes ?? config.DefaultExpectedPictureSizeBytes);
            if (activeBytes + requiredBytes > config.MaxActiveUploadBytesPerUser)
            {
                return new ValidationFailed("Upload byte quota exceeded. Wait for existing uploads to complete or expire.");
            }

            return new Success();
        }

        /// <summary>
        /// Maps a concurrency failure on an upload intent to the error matching the intent's current state,
        /// and detaches the failed entries so the scoped context stays usable.
        /// </summary>
        public static async Task<UploadIntentConcurrencyResult> CreateConcurrencyErrorAsync(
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

            UploadIntentConcurrencyResult? error = null;
            foreach (var entry in intentEntries)
            {
                var databaseValues = await entry.GetDatabaseValuesAsync(cancellationToken);
                error ??= MapCurrentState(databaseValues);
            }

            foreach (var entry in exception.Entries)
            {
                entry.State = EntityState.Detached;
            }

            return error ?? new Conflict(ChangedConcurrentlyMessage);
        }

        static UploadIntentConcurrencyResult MapCurrentState(PropertyValues? databaseValues)
        {
            if (databaseValues == null)
                return new NotFound(NotFoundMessage);

            var currentStatus = databaseValues.GetValue<UploadIntentStatus>(nameof(UploadIntent.Status));
            if (currentStatus == UploadIntentStatus.Consumed)
                return new Conflict(AlreadyConsumedMessage);

            if (currentStatus == UploadIntentStatus.Expired)
                return new ValidationFailed(ExpiredMessage);

            return new Conflict(ChangedConcurrentlyMessage);
        }

        public async Task<UploadIntentValidationResult> ValidateAndLoadAsync(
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
                return new NotFound(NotFoundMessage);
            }

            if (intent.Purpose != expectedPurpose)
            {
                return new ValidationFailed($"The upload intent is not valid for {expectedPurpose}.");
            }

            if (intent.IsConsumed)
                return new Conflict(AlreadyConsumedMessage);

            if (intent.IsExpiredAt(timeProvider.GetUtcNow().UtcDateTime))
                return new ValidationFailed(ExpiredMessage);

            var metadata = await storageService.HeadObjectAsync(intent.Bucket, intent.Key, cancellationToken);
            if (metadata == null)
            {
                return new NotFound("Uploaded object not found in storage. Upload the file first.");
            }

            var maxBytes = expectedPurpose == UploadIntentPurpose.TrackAudio
                ? config.MaxUploadBytes
                : config.MaxPictureUploadBytes;
            if (metadata.ContentLength > maxBytes)
                return new ValidationFailed($"Uploaded file exceeds the maximum allowed size of {maxBytes} bytes.");

            return intent;
        }
    }
}
