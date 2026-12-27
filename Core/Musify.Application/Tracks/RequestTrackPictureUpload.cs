using System.Data;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Tracks
{
    public union RequestTrackPictureUploadResult(TrackPictureUploadResponse, NotFound, Failure, ValidationFailed);

    public record RequestTrackPictureUploadCommand(
        long UserId,
        string FileType,
        string ContentType,
        long? ExpectedSizeBytes = null)
        : ICommand<RequestTrackPictureUploadResult>;

    public class RequestTrackPictureUploadCommandHandler(
        IDatabase database,
        UploadIntentValidator uploadIntentValidator,
        IStorageService storageService,
        ILogger<RequestTrackPictureUploadCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        TrackConfiguration trackConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration,
        TimeProvider timeProvider)
        : ICommandHandler<RequestTrackPictureUploadCommand, RequestTrackPictureUploadResult>
    {
        public async ValueTask<RequestTrackPictureUploadResult> Handle(
            RequestTrackPictureUploadCommand request,
            CancellationToken cancellationToken)
        {
            var userExists = await database.Users
                .AsNoTracking()
                .AnyAsync(user => user.Id == request.UserId, cancellationToken);
            if (!userExists)
            {
                logger.LogWarning("User {UserId} not found", request.UserId);
                return new NotFound($"User {request.UserId} not found");
            }

            var expectedSizeBytes = request.ExpectedSizeBytes
                ?? uploadIntentConfiguration.DefaultExpectedPictureSizeBytes;
            var objectName = $"{Guid.NewGuid()}.{request.FileType.TrimStart('.').ToLowerInvariant()}";
            var tempKey = trackConfiguration.Routes.BuildTemporalUploadPath(
                uploadIntentConfiguration.TemporalRootPrefix,
                request.UserId,
                objectName);

            try
            {
                var uploadUrl = await storageService.GetUploadUrlAsync(
                    storageConfiguration.Bucket,
                    tempKey,
                    request.ContentType,
                    TimeSpan.FromSeconds(uploadIntentConfiguration.UploadUrlExpiresInSeconds),
                    cancellationToken);

                await using var transaction = await database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

                var quotaCheck = await uploadIntentValidator.CheckQuotaAsync(
                    uploadIntentConfiguration,
                    request.UserId,
                    expectedSizeBytes,
                    1,
                    cancellationToken);
                if (quotaCheck is ValidationFailed quotaFailure)
                    return quotaFailure;

                var intent = new UploadIntent
                {
                    CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
                    UserId = request.UserId,
                    Bucket = storageConfiguration.Bucket,
                    Key = tempKey,
                    ObjectName = objectName,
                    ContentType = request.ContentType,
                    ExpectedSizeBytes = expectedSizeBytes,
                    Purpose = UploadIntentPurpose.TrackPicture,
                    ExpiresAt = timeProvider.GetUtcNow().UtcDateTime.AddSeconds(uploadIntentConfiguration.UploadIntentExpiresInSeconds)
                };

                await database.UploadIntents.AddAsync(intent, cancellationToken);
                await database.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                logger.LogInformation("Issued track picture upload intent {IntentId} for user {UserId}", intent.Id, request.UserId);

                return new TrackPictureUploadResponse(
                    intent.Id,
                    storageConfiguration.Bucket,
                    tempKey,
                    objectName,
                    request.ContentType,
                    uploadIntentConfiguration.UploadUrlExpiresInSeconds,
                    uploadUrl);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to generate track picture upload URL for user {UserId}", request.UserId);
                return new Failure("Failed to generate upload URL");
            }
        }
    }
}
