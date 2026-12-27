using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Services
{
    public union UploadIntentIssueResult(IReadOnlyList<IssuedUpload>, NotFound, Failure, ValidationFailed);

    /// <summary>
    /// Reserves uploads for a user: signs their URLs and stores one intent per file, which the use case that receives
    /// the file consumes later.
    /// </summary>
    public class UploadIntentIssuer(
        IDatabase database,
        UploadIntentValidator uploadIntentValidator,
        IStorageService storageService,
        ILogger<UploadIntentIssuer> logger,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration,
        AlbumConfiguration albumConfiguration,
        PlayListConfiguration playListConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration,
        TimeProvider timeProvider)
    {
        /// <summary>Issues every upload or none, and returns them in the order of the requests.</summary>
        public async Task<UploadIntentIssueResult> IssueAsync(
            long userId,
            IReadOnlyList<UploadRequest> requests,
            CancellationToken cancellationToken)
        {
            var userExists = await database.Users
                .AsNoTracking()
                .AnyAsync(user => user.Id == userId, cancellationToken);
            if (!userExists)
            {
                logger.LogWarning("User {UserId} not found", userId);
                return new NotFound($"User {userId} not found");
            }

            var intents = requests.Select(request => CreateIntent(userId, request)).ToList();

            try
            {
                var uploads = new List<IssuedUpload>();
                foreach (var intent in intents)
                    uploads.Add(await SignAsync(intent, cancellationToken));

                // Two simultaneous requests would otherwise both fit in the quota that is left for one.
                await using var transaction = await database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

                var quotaCheck = await uploadIntentValidator.CheckQuotaAsync(
                    uploadIntentConfiguration,
                    userId,
                    intents.Sum(intent => intent.ExpectedSizeBytes ?? 0),
                    intents.Count,
                    cancellationToken);
                if (quotaCheck is ValidationFailed quotaFailure)
                {
                    logger.LogWarning("User {UserId} failed upload intent quota check", userId);
                    return quotaFailure;
                }

                await database.UploadIntents.AddRangeAsync(intents, cancellationToken);
                await database.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                foreach (var intent in intents)
                    logger.LogInformation(
                        "Issued upload intent {IntentId} for user {UserId} ({Purpose})",
                        intent.Id,
                        userId,
                        intent.Purpose);

                return uploads;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(
                    exception,
                    "Failed to generate upload URLs for user {UserId} ({Purposes})",
                    userId,
                    intents.Select(intent => intent.Purpose));
                return new Failure(intents.Count == 1
                    ? "Failed to generate upload URL"
                    : "Failed to generate upload URLs");
            }
        }

        UploadIntent CreateIntent(long userId, UploadRequest request)
        {
            var issuedAt = timeProvider.GetUtcNow().UtcDateTime;
            var objectName = $"{Guid.NewGuid()}.{request.FileType.TrimStart('.').ToLowerInvariant()}";

            return new UploadIntent
            {
                CreatedAt = issuedAt,
                UserId = userId,
                Bucket = storageConfiguration.Bucket,
                Key = GetRoutes(request.Purpose).BuildTemporaryUploadPath(
                    uploadIntentConfiguration.TemporalRootPrefix,
                    userId,
                    objectName),
                ObjectName = objectName,
                ContentType = request.ContentType,
                ExpectedSizeBytes = request.ExpectedSizeBytes ?? GetDefaultSizeBytes(request.Purpose),
                Purpose = request.Purpose,
                ExpiresAt = issuedAt.AddSeconds(uploadIntentConfiguration.UploadIntentExpiresInSeconds)
            };
        }

        async Task<IssuedUpload> SignAsync(UploadIntent intent, CancellationToken cancellationToken)
        {
            var uploadUrl = await storageService.GetUploadUrlAsync(
                intent.Bucket,
                intent.Key,
                intent.ContentType,
                TimeSpan.FromSeconds(uploadIntentConfiguration.UploadUrlExpiresInSeconds),
                cancellationToken);

            return new IssuedUpload(
                intent.Id,
                intent.Bucket,
                intent.Key,
                intent.ObjectName,
                intent.ContentType,
                uploadUrl,
                uploadIntentConfiguration.UploadUrlExpiresInSeconds);
        }

        PictureRoutes GetRoutes(UploadIntentPurpose purpose) => purpose switch
        {
            UploadIntentPurpose.TrackPicture => trackConfiguration.Routes,
            UploadIntentPurpose.TrackAudio => trackConfiguration.Routes,
            UploadIntentPurpose.AlbumPicture => albumConfiguration.Routes,
            UploadIntentPurpose.PlayListPicture => playListConfiguration.Routes,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "The purpose has no uploads folder.")
        };

        long GetDefaultSizeBytes(UploadIntentPurpose purpose) => purpose == UploadIntentPurpose.TrackAudio
            ? uploadIntentConfiguration.DefaultExpectedAudioSizeBytes
            : uploadIntentConfiguration.DefaultExpectedPictureSizeBytes;
    }
}
