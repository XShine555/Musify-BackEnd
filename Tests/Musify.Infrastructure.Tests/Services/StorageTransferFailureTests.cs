using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Tests.TestSupport;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Services;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    public sealed class StorageTransferFailureTests
    {
        [Fact]
        public async Task PartialTransferFailure_CleansAttemptedObjectsAndPreservesOriginalError()
        {
            await using var database = await TestDatabase.CreateAsync();
            var s3 = Substitute.For<IAmazonS3>();
            var failure = new IOException("Second upload failed.");
            var requests = 0;
            s3.PutObjectAsync(Arg.Any<PutObjectRequest>(), Arg.Any<CancellationToken>())
                .Returns(_ => Interlocked.Increment(ref requests) == 1
                    ? Task.FromResult(new PutObjectResponse())
                    : Task.FromException<PutObjectResponse>(failure));

            var service = new StorageService(database, s3, NullLogger<StorageService>.Instance,
                new InfrastructureStorageConfiguration
                {
                    Address = "http://localhost",
                    AccessKey = "test",
                    SecretAccessKey = "test"
                },
                TimeProvider.System);
            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(directory);

            try
            {
                await File.WriteAllTextAsync(Path.Combine(directory, "first.txt"), "one", TestContext.Current.CancellationToken);
                await File.WriteAllTextAsync(Path.Combine(directory, "second.txt"), "two", TestContext.Current.CancellationToken);

                var thrown = await Assert.ThrowsAsync<IOException>(() =>
                    service.TransferFilesAsync(directory, "bucket", "processed", TestContext.Current.CancellationToken));

                Assert.Same(failure, thrown);
                await s3.Received(1).DeleteObjectAsync(
                    Arg.Is<DeleteObjectRequest>(request => request.Key == "processed/first.txt"), Arg.Any<CancellationToken>());
                await s3.Received(1).DeleteObjectAsync(
                    Arg.Is<DeleteObjectRequest>(request => request.Key == "processed/second.txt"), Arg.Any<CancellationToken>());
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
