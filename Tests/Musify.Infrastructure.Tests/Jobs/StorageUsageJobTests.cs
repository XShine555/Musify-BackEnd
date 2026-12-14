using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Administration;
using Musify.Infrastructure.Jobs;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Jobs
{
    public sealed class StorageUsageJobTests
    {
        const string Bucket = "musify-test";

        static StorageObject Object(string key, long sizeBytes) =>
            new StorageObject(key, TestClock.Now, sizeBytes);

        static IStorageService CreateStorage(params StorageObject[] objects)
        {
            var storage = Substitute.For<IStorageService>();
            storage
                .ListObjectsAsync(Bucket, Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => objects
                    .Where(item => item.Key.StartsWith(call.ArgAt<string>(1) + "/", StringComparison.Ordinal))
                    .ToAsyncEnumerable());
            return storage;
        }

        static (StorageUsageJob Job, ServiceProvider Provider) CreateJob(
            TestDatabase database,
            IStorageService storage,
            StorageUsageConfiguration configuration)
        {
            var services = new ServiceCollection();
            services.AddSingleton<IDatabase>(database);
            services.AddSingleton(storage);
            var provider = services.BuildServiceProvider();

            var job = new StorageUsageJob(
                provider.GetRequiredService<IServiceScopeFactory>(),
                NullLogger<StorageUsageJob>.Instance,
                new ApplicationStorageConfiguration { Bucket = Bucket },
                configuration,
                new TrackConfiguration(),
                new PlayListConfiguration(),
                new AlbumConfiguration(),
                TestClock.Create());

            return (job, provider);
        }

        [Fact]
        public async Task RunAsync_GroupsObjectSizesByCategoryAndStoresASnapshot()
        {
            await using var database = await TestDatabase.CreateAsync();
            var storage = CreateStorage(
                Object("Tracks/OriginalAudios/a.mp3", 1000),
                Object("Tracks/ProcessedAudios/folder/audio.m4a", 500),
                Object("uploads/7/Tracks/OriginalAudios/b.flac", 2000),
                Object("Tracks/SmallPictures/a.webp", 10),
                Object("Tracks/OriginalPictures/a.PNG", 20),
                Object("PlayLists/MediumPictures/p.jpg", 30),
                Object("Albums/LargePictures/c.webp", 40),
                Object("Tracks/ProcessedAudios/folder/manifest.json", 3),
                Object("temp/7/Tracks/upload.mp3", 99999),
                Object("somewhere-else/file.bin", 88888));
            var (job, provider) = CreateJob(database, storage, new StorageUsageConfiguration());
            await using var _ = provider;

            await job.RunAsync(TestContext.Current.CancellationToken);

            var snapshot = await database.StorageUsageSnapshots.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(3500 + 3, snapshot.AudioBytes);
            Assert.Equal(10 + 20 + 30 + 40, snapshot.ImageBytes);
            Assert.Equal(0, snapshot.MetadataBytes);
            Assert.Equal(4, snapshot.AudioFileCount);
            Assert.Equal(4, snapshot.ImageFileCount);
            Assert.Equal(0, snapshot.MetadataFileCount);
            Assert.Equal(TestClock.Now, snapshot.MeasuredAt);
        }

        [Fact]
        public async Task RunAsync_ObjectsOutsideAudioAndImageFolders_CountAsMetadata()
        {
            await using var database = await TestDatabase.CreateAsync();
            var storage = CreateStorage(
                Object("Tracks/index.json", 7),
                Object("Albums/notes.txt", 5),
                Object("Tracks/SmallPictures/a.webp", 1));
            var (job, provider) = CreateJob(database, storage, new StorageUsageConfiguration());
            await using var _ = provider;

            await job.RunAsync(TestContext.Current.CancellationToken);

            var snapshot = await database.StorageUsageSnapshots.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(0, snapshot.AudioBytes);
            Assert.Equal(1, snapshot.ImageBytes);
            Assert.Equal(12, snapshot.MetadataBytes);
            Assert.Equal(0, snapshot.AudioFileCount);
            Assert.Equal(1, snapshot.ImageFileCount);
            Assert.Equal(2, snapshot.MetadataFileCount);
        }

        [Fact]
        public async Task RunAsync_DeletesSnapshotsPastTheRetentionWindowOnly()
        {
            await using var database = await TestDatabase.CreateAsync();
            database.StorageUsageSnapshots.AddRange(
                new StorageUsageSnapshot
                {
                    MeasuredAt = TestClock.Now.AddDays(-31),
                    AudioBytes = 1,
                    ImageBytes = 1,
                    MetadataBytes = 1
                },
                new StorageUsageSnapshot
                {
                    MeasuredAt = TestClock.Now.AddDays(-29),
                    AudioBytes = 2,
                    ImageBytes = 2,
                    MetadataBytes = 2
                });
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
            var (job, provider) = CreateJob(
                database,
                CreateStorage(),
                new StorageUsageConfiguration { SnapshotRetentionDays = 30 });
            await using var _ = provider;

            await job.RunAsync(TestContext.Current.CancellationToken);

            database.ChangeTracker.Clear();
            var measuredAt = await database.StorageUsageSnapshots
                .OrderBy(snapshot => snapshot.MeasuredAt)
                .Select(snapshot => snapshot.MeasuredAt)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal([TestClock.Now.AddDays(-29), TestClock.Now], measuredAt);
        }

        [Fact]
        public async Task RunAsync_ListingFails_StoresNoSnapshot()
        {
            await using var database = await TestDatabase.CreateAsync();
            var storage = Substitute.For<IStorageService>();
            storage
                .ListObjectsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => ThrowingListingAsync());
            var (job, provider) = CreateJob(database, storage, new StorageUsageConfiguration());
            await using var _ = provider;

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => job.RunAsync(TestContext.Current.CancellationToken));

            Assert.Empty(await database.StorageUsageSnapshots.ToListAsync(TestContext.Current.CancellationToken));
        }

        static async IAsyncEnumerable<StorageObject> ThrowingListingAsync()
        {
            await Task.CompletedTask;
            throw new InvalidOperationException("Storage unavailable");
#pragma warning disable CS0162
            yield break;
#pragma warning restore CS0162
        }
    }
}
