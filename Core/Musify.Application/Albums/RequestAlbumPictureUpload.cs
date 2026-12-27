using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Musify.Application.Albums.Responses;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Application.Albums
{
    public union RequestAlbumPictureUploadResult(AlbumPictureUploadResponse, NotFound, Failure, ValidationFailed);

    public record RequestAlbumPictureUploadCommand(
        long UserId,
        string FileType,
        string ContentType,
        long? ExpectedSizeBytes = null)
        : ICommand<RequestAlbumPictureUploadResult>;

    public class RequestAlbumPictureUploadCommandHandler(
        IDatabase database,
        UploadIntentValidator uploadIntentValidator,
        IStorageService storageService,
        ILogger<RequestAlbumPictureUploadCommandHandler> logger,
        ApplicationStorageConfiguration storageConfiguration,
        AlbumConfiguration albumConfiguration,
        UploadIntentConfiguration uploadIntentConfiguration,
        TimeProvider timeProvider)
        : ICommandHandler<RequestAlbumPictureUploadCommand, RequestAlbumPictureUploadResult>
    {
        public async ValueTask<RequestAlbumPictureUploadResult> Handle(RequestAlbumPictureUploadCommand request, CancellationToken cancellationToken)
        {
            var userExists = await database.Users
                .AsNoTracking()
                .AnyAsync(u => u.Id == request.UserId, cancellationToken);
            if (!userExists)
            {
                logger.LogWarning("User {UserId} not found", request.UserId);
                return new NotFound($"User {request.UserId} not found");
            }

            var effectiveSizeBytes = request.ExpectedSizeBytes
                ?? uploadIntentConfiguration.DefaultExpectedPictureSizeBytes;

            var objectName = $"{Guid.NewGuid()}.{request.FileType.TrimStart('.').ToLowerInvariant()}";

            var tempKey = albumConfiguration.Routes.BuildTemporalUploadPath(
                uploadIntentConfiguration.TemporalRootPrefix, request.UserId, objectName);

            try
            {
                var uploadUrl = await storageService.GetUploadUrlAsync(
                    storageConfiguration.Bucket,
                    tempKey,
                    request.ContentType,
                    TimeSpan.FromSeconds(uploadIntentConfiguration.UploadUrlExpiresInSeconds),
                    cancellationToken);

                await using var transaction = await database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable, cancellationToken);

                var quotaCheck = await uploadIntentValidator.CheckQuotaAsync(
                    uploadIntentConfiguration,
                    request.UserId, effectiveSizeBytes, 1, cancellationToken);
                if (quotaCheck is ValidationFailed quotaFailure)
                {
                    logger.LogWarning("User {UserId} failed upload intent quota check", request.UserId);
                    return quotaFailure;
                }

                var intent = new UploadIntent
                {
                    CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
                    UserId = request.UserId,
                    Bucket = storageConfiguration.Bucket,
                    Key = tempKey,
                    ObjectName = objectName,
                    ContentType = request.ContentType,
                    ExpectedSizeBytes = effectiveSizeBytes,
                    Purpose = UploadIntentPurpose.AlbumPicture,
                    ExpiresAt = timeProvider.GetUtcNow().UtcDateTime.AddSeconds(uploadIntentConfiguration.UploadIntentExpiresInSeconds),
                };

                await database.UploadIntents.AddAsync(intent, cancellationToken);
                await database.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                logger.LogInformation("Issued upload intent {IntentId} for user {UserId} (AlbumPicture, temp key: {Key})", intent.Id, request.UserId, tempKey);

                return new AlbumPictureUploadResponse(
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
                logger.LogError(exception, "Failed to generate album picture upload URL for user {UserId}", request.UserId);
                return new Failure("Failed to generate upload URL");
            }
        }
    }
}
