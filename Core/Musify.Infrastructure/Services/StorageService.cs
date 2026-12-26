using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using MimeMapping;
using Musify.Application.Contracts;
using Musify.Application.Shared;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Configuration;
using ObjectMetaData = Musify.Application.Contracts.ObjectMetaData;

namespace Musify.Infrastructure.Services
{
    public class StorageService(IDatabase database, IAmazonS3 amazonS3, ILogger<StorageService> logger,
        InfrastructureStorageConfiguration storageClientConfiguration,
        TimeProvider timeProvider)
        : IStorageService
    {
        public async Task<Stream> GetFileAsync(string bucket, string key, CancellationToken cancellationToken)
        {
            var request = new GetObjectRequest
            {
                BucketName = bucket,
                Key = key,
            };

            try
            {
                var response = await amazonS3.GetObjectAsync(request, cancellationToken);
                logger.LogDebug("Retrieved file from S3 {Bucket}/{Key}", bucket, key);
                return response.ResponseStream;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to get file from S3 {Bucket}/{Key}", bucket, key);
                throw;
            }
        }

        public async Task<Stream?> TryGetFileAsync(string bucket, string key, CancellationToken cancellationToken)
        {
            var request = new GetObjectRequest
            {
                BucketName = bucket,
                Key = key,
            };

            try
            {
                var response = await amazonS3.GetObjectAsync(request, cancellationToken);
                logger.LogDebug("Retrieved file from S3 {Bucket}/{Key}", bucket, key);
                return response.ResponseStream;
            }
            catch (AmazonS3Exception exception) when (exception.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                logger.LogWarning("File not found in S3 {Bucket}/{Key}", bucket, key);
                return null;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to get file from S3 {Bucket}/{Key}", bucket, key);
                throw;
            }
        }

        public async Task<string> GetUrlAsync(string bucket, string key, TimeSpan expirationTime, CancellationToken cancellationToken)
        {
            var request = new GetPreSignedUrlRequest
            {
                BucketName = bucket,
                Key = key,
                Expires = timeProvider.GetUtcNow().UtcDateTime + expirationTime,
                Protocol = storageClientConfiguration.UseHttp ? Protocol.HTTP : Protocol.HTTPS
            };

            logger.LogDebug("Generating pre-signed URL for {Bucket}/{Key}", bucket, key);
            return await amazonS3.GetPreSignedURLAsync(request);
        }

        public async Task<string> GetUploadUrlAsync(
            string bucket,
            string key,
            string contentType,
            TimeSpan expirationTime,
            CancellationToken cancellationToken,
            bool preventOverwrite = true)
        {
            var request = new GetPreSignedUrlRequest
            {
                BucketName = bucket,
                Key = key,
                Expires = timeProvider.GetUtcNow().UtcDateTime + expirationTime,
                Protocol = storageClientConfiguration.UseHttp ? Protocol.HTTP : Protocol.HTTPS,
                Verb = HttpVerb.PUT,
                ContentType = contentType
            };

            if (preventOverwrite)
                request.Headers["If-None-Match"] = "*";

            logger.LogDebug("Generating pre-signed upload URL for {Bucket}/{Key}", bucket, key);
            return await amazonS3.GetPreSignedURLAsync(request);
        }

        public async Task<ObjectMetaData?> HeadObjectAsync(string bucket, string key, CancellationToken cancellationToken)
        {
            try
            {
                var response = await amazonS3.GetObjectMetadataAsync(bucket, key, cancellationToken);
                return new ObjectMetaData(response.Headers.ContentType, response.ContentLength);
            }
            catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "HEAD failed for {Bucket}/{Key}", bucket, key);
                throw;
            }
        }

        public async Task RemoveFileAsync(string bucket, string key, CancellationToken cancellationToken)
        {
            var request = new DeleteObjectRequest
            {
                BucketName = bucket,
                Key = key,
            };

            logger.LogDebug("Removing file from S3 {Bucket}/{Key}", bucket, key);
            await amazonS3.DeleteObjectAsync(request, cancellationToken);
        }

        public async Task<IReadOnlyList<string>> TransferFilesAsync(
            string sourceDirectory,
            string bucket,
            string route,
            CancellationToken cancellationToken)
        {
            var uploadedKeys = new List<string>();

            try
            {
                foreach (var filePath in Directory.EnumerateFiles(sourceDirectory))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var key = StorageKey.Combine(route, Path.GetFileName(filePath));
                    uploadedKeys.Add(key);
                    await UploadFileAsync(filePath, bucket, key, cancellationToken);
                }

                return uploadedKeys;
            }
            catch
            {
                // A failed activity has no compensation log, so undo partial transfers here.
                using var cleanupCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));

                foreach (var key in uploadedKeys)
                {
                    try
                    {
                        await RemoveFileAsync(bucket, key, cleanupCancellation.Token);
                    }
                    catch (Exception exception)
                    {
                        logger.LogWarning(exception, "Failed to clean up partial transfer {Bucket}/{Key}", bucket, key);
                    }
                }

                throw;
            }
        }

        public async Task UploadFileAsync(string filePath, string bucket, string key, CancellationToken cancellationToken)
        {
            await using var fileStream = File.OpenRead(filePath);
            var contentType = MimeUtility.GetMimeMapping(filePath);

            await UploadFileAsync(fileStream, contentType, bucket, key, cancellationToken);
        }

        public async Task UploadFileAsync(Stream sourceStream, string contentType, string bucket, string key, CancellationToken cancellationToken)
        {
            var request = new PutObjectRequest
            {
                BucketName = bucket,
                ContentType = contentType,
                InputStream = sourceStream,
                Key = key
            };

            var upload = new Upload
            {
                CreatedTime = timeProvider.GetUtcNow().UtcDateTime,
                Id = Guid.NewGuid(),
                Bucket = bucket,
                Key = key,
                ContentType = contentType
            };
            await database.Uploads.AddAsync(upload, cancellationToken);

            await amazonS3.PutObjectAsync(request, cancellationToken);

            upload.State = UploadState.Successful;
            await database.SaveChangesAsync(cancellationToken);
            logger.LogDebug("Saved upload record for {Bucket}/{Key}", bucket, key);
        }

        public async Task CopyFileAsync(string sourceBucket, string sourceKey, string destinationBucket, string destinationKey,
            CancellationToken cancellationToken)
        {
            var request = new CopyObjectRequest
            {
                SourceBucket = sourceBucket,
                SourceKey = sourceKey,
                DestinationBucket = destinationBucket,
                DestinationKey = destinationKey
            };

            await amazonS3.CopyObjectAsync(request, cancellationToken);
            logger.LogDebug("Copied file from {SourceBucket}/{SourceKey} to {DestinationBucket}/{DestinationKey}",
                sourceBucket, sourceKey, destinationBucket, destinationKey);
        }

        public async IAsyncEnumerable<StorageObject> ListObjectsAsync(
            string bucket, string prefix, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var listRequest = new ListObjectsV2Request
            {
                BucketName = bucket,
                Prefix = prefix.EndsWith('/') ? prefix : $"{prefix}/"
            };

            ListObjectsV2Response listResponse;
            do
            {
                listResponse = await amazonS3.ListObjectsV2Async(listRequest, cancellationToken);
                foreach (var s3Object in listResponse.S3Objects ?? [])
                {
                    yield return new StorageObject(
                        s3Object.Key,
                        (s3Object.LastModified ?? timeProvider.GetUtcNow().UtcDateTime).ToUniversalTime(),
                        s3Object.Size ?? 0);
                }

                listRequest.ContinuationToken = listResponse.NextContinuationToken;
            }
            while (listResponse.IsTruncated.HasValue && listResponse.IsTruncated.Value);
        }

        public async Task RemoveFolderAsync(string bucket, string folderKey, CancellationToken cancellationToken)
        {
            var prefix = folderKey.EndsWith('/') ? folderKey : $"{folderKey}/";
            var listRequest = new ListObjectsV2Request
            {
                BucketName = bucket,
                Prefix = prefix
            };

            ListObjectsV2Response listResponse;
            do
            {
                listResponse = await amazonS3.ListObjectsV2Async(listRequest, cancellationToken);

                if (listResponse.S3Objects == null || listResponse.S3Objects.Count == 0)
                    break;

                var deleteRequest = new DeleteObjectsRequest
                {
                    BucketName = bucket,
                    Objects = listResponse.S3Objects
                        .Select(o => new KeyVersion { Key = o.Key })
                        .ToList()
                };

                var deleteResponse = await amazonS3.DeleteObjectsAsync(deleteRequest, cancellationToken);

                var deleteErrors = deleteResponse.DeleteErrors ?? [];
                if (deleteErrors.Count > 0)
                {
                    var errors = string.Join(", ", deleteErrors.Select(e => $"{e.Key}: {e.Message}"));
                    throw new InvalidOperationException($"Failed to delete some objects in folder {folderKey}: {errors}");
                }

                listRequest.ContinuationToken = listResponse.NextContinuationToken;
            } while (listResponse.IsTruncated.HasValue && listResponse.IsTruncated.Value);
        }
    }
}
