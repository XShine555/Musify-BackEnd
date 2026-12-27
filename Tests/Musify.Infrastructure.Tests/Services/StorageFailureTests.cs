using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    public sealed class StorageFailureTests
    {
        readonly ILogger<StorageService> _logger = Substitute.For<ILogger<StorageService>>();

        readonly AmazonS3Exception _failure = new AmazonS3Exception("The storage is down.");

        StorageService CreateService()
        {
            var s3 = Substitute.For<IAmazonS3>();
            s3.GetObjectAsync(Arg.Any<GetObjectRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(_failure);
            s3.GetObjectMetadataAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(_failure);

            return new StorageService(
                s3,
                _logger,
                new InfrastructureStorageConfiguration
                {
                    Address = "http://localhost",
                    AccessKey = "test",
                    SecretAccessKey = "test"
                },
                TimeProvider.System);
        }

        [Fact]
        public async Task FailedRead_ReachesTheCallerWhichIsTheOneThatLogsIt()
        {
            var service = CreateService();
            var token = TestContext.Current.CancellationToken;

            Assert.Same(_failure, await Assert.ThrowsAsync<AmazonS3Exception>(() => service.GetFileAsync("bucket", "key", token)));
            Assert.Same(_failure, await Assert.ThrowsAsync<AmazonS3Exception>(() => service.TryGetFileAsync("bucket", "key", token)));
            Assert.Same(_failure, await Assert.ThrowsAsync<AmazonS3Exception>(() => service.HeadObjectAsync("bucket", "key", token)));

            Assert.DoesNotContain(LogLevel.Error, _logger.ReceivedCalls().Select(call => call.GetArguments()[0]));
        }
    }
}
