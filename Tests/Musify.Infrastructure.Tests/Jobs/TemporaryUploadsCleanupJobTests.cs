using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Infrastructure.Jobs;
using Musify.Tests.Shared;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Musify.Infrastructure.Tests.Jobs
{
    public sealed class TemporaryUploadsCleanupJobTests
    {
        const string Bucket = "musify-test";

        const int RetentionDays = 3;

        readonly IStorageService _storage = Substitute.For<IStorageService>();

        async Task RunAsync(CancellationToken cancellationToken, params StorageObject[] objects)
        {
            var configuration = new UploadIntentConfiguration { TemporalUploadsRetentionDays = RetentionDays };
            _storage
                .ListObjectsAsync(Bucket, configuration.TemporalRootPrefix, Arg.Any<CancellationToken>())
                .Returns(objects.ToAsyncEnumerable());
            await using var provider = new ServiceCollection().AddSingleton(_storage).BuildServiceProvider();
            var job = new TemporaryUploadsCleanupJob(
                provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<TemporaryUploadsCleanupJob>.Instance,
                new ApplicationStorageConfiguration { Bucket = Bucket },
                configuration,
                TestClock.Create());

            await job.RunAsync(cancellationToken);
        }

        static StorageObject Upload(string key, TimeSpan age) => new StorageObject(key, TestClock.Now - age, SizeBytes: 1);

        [Fact]
        public async Task RunAsync_RemovesOnlyTheUploadsPastTheRetention()
        {
            var retention = TimeSpan.FromDays(RetentionDays);

            await RunAsync(
                TestContext.Current.CancellationToken,
                Upload("temporal/old", retention + TimeSpan.FromSeconds(1)),
                Upload("temporal/at-the-limit", retention),
                Upload("temporal/new", TimeSpan.Zero));

            await _storage.Received(1).RemoveFileAsync(Bucket, "temporal/old", Arg.Any<CancellationToken>());
            await _storage.Received(1).RemoveFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task RunAsync_OneRemovalFails_ContinuesWithTheRest()
        {
            var age = TimeSpan.FromDays(RetentionDays + 1);
            _storage.RemoveFileAsync(Bucket, "temporal/locked", Arg.Any<CancellationToken>())
                .ThrowsAsync(new IOException("The storage is not available."));

            await RunAsync(TestContext.Current.CancellationToken, Upload("temporal/locked", age), Upload("temporal/next", age));

            await _storage.Received(1).RemoveFileAsync(Bucket, "temporal/next", Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task RunAsync_ServiceStops_DoesNotContinueWithTheRest()
        {
            var age = TimeSpan.FromDays(RetentionDays + 1);
            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            _storage.RemoveFileAsync(Bucket, "temporal/first", Arg.Any<CancellationToken>())
                .Returns(async _ =>
                {
                    await stopping.CancelAsync();
                    stopping.Token.ThrowIfCancellationRequested();
                });

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                RunAsync(stopping.Token, Upload("temporal/first", age), Upload("temporal/next", age)));

            await _storage.DidNotReceive().RemoveFileAsync(Bucket, "temporal/next", Arg.Any<CancellationToken>());
        }
    }
}
