using Amazon.S3;
using DotNet.Testcontainers.Builders;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Application.Albums;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit;
using Musify.Infrastructure.Persistence;
using Musify.Infrastructure.Services;
using Musify.Infrastructure.Tests.TestSupport;
using NSubstitute;
using SkiaSharp;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    [Collection(InfrastructureCollection.Name)]
    public sealed class PictureCleanUpWorkflowTests(InfrastructureTestFixture fixture)
    {
        const string Bucket = InfrastructureTestFixture.S3Bucket;

        readonly AlbumRoutes _routes = new AlbumConfiguration().Routes;

        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task RunWithWorkerAsync(Func<IServiceProvider, IStorageService, Task> testAsync)
        {
            await using var rabbit = new ContainerBuilder("rabbitmq:4-management-alpine")
                .WithName($"tmp-review-{Guid.NewGuid():N}")
                .WithEnvironment("RABBITMQ_DEFAULT_USER", "musify-test")
                .WithEnvironment("RABBITMQ_DEFAULT_PASS", "musify-test-password")
                .WithPortBinding(5672, assignRandomHostPort: true)
                .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server startup complete"))
                .Build();
            await rabbit.StartAsync(Token);

            var directory = Directory.CreateTempSubdirectory();
            using var host = CreateWorker(
                $"rabbitmq://{rabbit.Hostname}:{rabbit.GetMappedPublicPort(5672)}",
                directory.FullName);

            try
            {
                await host.StartAsync(Token);
                await using var scope = host.Services.CreateAsyncScope();
                await testAsync(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<IStorageService>());
            }
            finally
            {
                await host.StopAsync(TimeSpan.FromSeconds(30));
                directory.Delete(recursive: true);
            }
        }

        [Fact]
        public Task ReplacedPicture_IsDeleted_AndThenTheOnesOfTheDeletedAlbum() =>
            RunWithWorkerAsync(async (services, storage) =>
            {
                var user = TestEntities.User(DateTime.UtcNow.Ticks);
                var album = await CreateAlbumWithPicturesAsync(services, storage, user);
                var previousKeys = GetKeys(album);
                var sourceKey = CreateOriginalKey(album);
                await UploadPictureAsync(storage, sourceKey);
                await PublishChangesAsync(services, album, sourceKey);
                await WaitUntilDeletedAsync(storage, previousKeys);

                var currentKeys = GetKeys(await ReadAlbumAsync(album.Id));
                foreach (var key in currentKeys)
                    Assert.NotNull(await storage.HeadObjectAsync(Bucket, key, Token));

                var result = await new DeleteAlbumCommandHandler(
                        services.GetRequiredService<Database>(),
                        services.GetRequiredService<IEventBus>(),
                        NullLogger<DeleteAlbumCommandHandler>.Instance)
                    .Handle(new DeleteAlbumCommand(user.Id, album.Id), Token);

                Assert.IsType<Success>(result.Value);
                await WaitUntilDeletedAsync(storage, currentKeys);
            });

        [Fact]
        public Task FailedChange_DeletesItsOriginal_AndKeepsTheCurrentPicture() =>
            RunWithWorkerAsync(async (services, storage) =>
            {
                var album = await CreateAlbumWithPicturesAsync(services, storage, TestEntities.User(DateTime.UtcNow.Ticks));
                var brokenKey = CreateOriginalKey(album);
                await using var broken = new MemoryStream("not a picture"u8.ToArray());
                await storage.UploadFileAsync(broken, "image/png", Bucket, brokenKey, Token);

                await PublishChangesAsync(services, album, brokenKey);
                await WaitUntilDeletedAsync(storage, [brokenKey]);

                Assert.Equal(GetKeys(album), GetKeys(await ReadAlbumAsync(album.Id)));
                foreach (var key in GetKeys(album))
                    Assert.NotNull(await storage.HeadObjectAsync(Bucket, key, Token));
            });

        [Fact]
        public Task SimultaneousChanges_LeaveOnlyTheFilesOfOne() =>
            RunWithWorkerAsync(async (services, storage) =>
            {
                var existingKeys = await ListKeysAsync(storage);
                var album = await CreateAlbumWithPicturesAsync(services, storage, TestEntities.User(DateTime.UtcNow.Ticks));
                string[] sourceKeys = [CreateOriginalKey(album), CreateOriginalKey(album)];
                foreach (var sourceKey in sourceKeys)
                    await UploadPictureAsync(storage, sourceKey);

                // The lock holds both changes after each has read the same current picture and before it saves its own.
                await using (var locking = fixture.CreateDatabase())
                await using (var transaction = await locking.Database.BeginTransactionAsync(Token))
                {
                    await locking.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Albums" WHERE "Id" = {album.Id} FOR UPDATE""", Token);
                    await PublishChangesAsync(services, album, sourceKeys);
                    await WaitForBlockedUpdatesAsync(expectedCount: 2);
                }

                string[] currentKeys = [];
                string[] storedKeys = [];
                var deadline = TimeProvider.System.GetUtcNow().AddSeconds(30);
                do
                {
                    await Task.Delay(250, Token);
                    currentKeys = GetKeys(await ReadAlbumAsync(album.Id)).Order().ToArray();
                    storedKeys = (await ListKeysAsync(storage)).Except(existingKeys).Order().ToArray();
                }
                while (!storedKeys.SequenceEqual(currentKeys) && TimeProvider.System.GetUtcNow() < deadline);

                Assert.Equal(currentKeys, storedKeys);
                Assert.Contains(GetKeys(await ReadAlbumAsync(album.Id))[0], sourceKeys);
            });

        async Task WaitForBlockedUpdatesAsync(int expectedCount)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(1));
            await using var database = fixture.CreateDatabase();

            while (await database.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM pg_stat_activity
                WHERE wait_event_type = 'Lock' AND query LIKE '%UPDATE "Albums"%'
                """).SingleAsync(timeout.Token) < expectedCount)
            {
                await Task.Delay(100, timeout.Token);
            }
        }

        async Task<HashSet<string>> ListKeysAsync(IStorageService storage)
        {
            var keys = new HashSet<string>();
            foreach (var prefix in new[] { _routes.ParentFolders, _routes.UploadsFolder })
            {
                await foreach (var stored in storage.ListObjectsAsync(Bucket, prefix, Token))
                    keys.Add(stored.Key);
            }

            return keys;
        }

        async Task<Album> ReadAlbumAsync(Guid albumId)
        {
            await using var database = fixture.CreateDatabase();
            return await database.Albums.AsNoTracking().SingleAsync(stored => stored.Id == albumId, Token);
        }

        string CreateOriginalKey(Album album) =>
            _routes.BuildOriginalPicturePath(album.OwnerUserId, $"{Guid.NewGuid()}.png");

        IHost CreateWorker(string rabbitAddress, string temporaryDirectory)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = fixture.ConnectionString,
                ["MassTransit:Address"] = rabbitAddress,
                ["MassTransit:Username"] = "musify-test",
                ["MassTransit:Password"] = "musify-test-password",
                ["Workers:Routes:TemporaryFilesDirectory"] = temporaryDirectory
            }).Build();

            return new HostBuilder().ConfigureServices(services =>
            {
                services.AddLogging(logging => logging.AddConsole().SetMinimumLevel(LogLevel.Warning));
                services.AddSingleton(new ApplicationStorageConfiguration { Bucket = Bucket });
                services.AddSingleton(new TrackConfiguration());
                services.AddSingleton(new PlayListConfiguration());
                services.AddSingleton(new AlbumConfiguration());
                services.AddSingleton(new InfrastructureStorageConfiguration
                {
                    Address = fixture.S3ServiceUrl,
                    AccessKey = InfrastructureTestFixture.S3AccessKey,
                    SecretAccessKey = InfrastructureTestFixture.S3SecretKey,
                    ForcePathStyle = true,
                    UseHttp = true
                });
                services.AddSingleton<IAmazonS3>(fixture.CreateS3Client());
                services.AddScoped<IStorageService, StorageService>();
                services.AddSingleton(Substitute.For<IAudioTranscoderService>());
                services.AddHttpClient();
                services.AddPictureService(configuration);
                services.AddDatabase(configuration);
                services.AddMassTransitConsumers(configuration);
                services.AddScoped<IEventBus, MassTransitEventBus>();
                services.Configure<MassTransitHostOptions>(options => options.WaitUntilStarted = true);
            }).Build();
        }

        string[] GetKeys(Album album)
        {
            var pictures = album.Pictures;
            Assert.NotNull(pictures);
            Assert.NotNull(pictures.OriginalKey);

            return
            [
                pictures.OriginalKey,
                _routes.BuildSmallPicturePath(pictures.SmallName),
                _routes.BuildMediumPicturePath(pictures.MediumName),
                _routes.BuildLargePicturePath(pictures.LargeName)
            ];
        }

        async Task<Album> CreateAlbumWithPicturesAsync(IServiceProvider services, IStorageService storage, User user)
        {
            var prefix = Guid.NewGuid();
            var album = TestEntities.Album(user.Id, pictures: new AlbumPictures
            {
                OriginalName = $"{prefix}.png",
                OriginalKey = _routes.BuildOriginalPicturePath(userId: 77, $"{prefix}.png"),
                SmallName = $"{prefix}-s.webp",
                MediumName = $"{prefix}-m.webp",
                LargeName = $"{prefix}-l.webp"
            });
            foreach (var key in GetKeys(album))
                await UploadPictureAsync(storage, key);

            var database = services.GetRequiredService<Database>();
            database.AddRange(user, album);
            await database.SaveChangesAsync(Token);
            database.ChangeTracker.Clear();

            return album;
        }

        async Task UploadPictureAsync(IStorageService storage, string key)
        {
            using var image = new SKBitmap(32, 32);
            image.Erase(SKColors.Red);
            await using var source = new MemoryStream();
            Assert.True(image.Encode(source, SKEncodedImageFormat.Png, quality: 100));
            source.Position = 0;
            await storage.UploadFileAsync(source, "image/png", Bucket, key, Token);
        }

        async Task PublishChangesAsync(IServiceProvider services, Album album, params string[] sourceKeys)
        {
            var eventBus = services.GetRequiredService<IEventBus>();
            foreach (var sourceKey in sourceKeys)
            {
                await eventBus.PublishAsync(
                    new ChangeAlbumPictureEvent(
                        album.Id,
                        Bucket,
                        sourceKey,
                        new ImageSize(_routes.SmallPicturesPath, 16, 16),
                        new ImageSize(_routes.MediumPicturesPath, 16, 16),
                        new ImageSize(_routes.LargePicturesPath, 16, 16)),
                    Token);
            }

            await services.GetRequiredService<Database>().SaveChangesAsync(Token);
        }

        async Task WaitUntilDeletedAsync(IStorageService storage, IReadOnlyList<string> keys)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(1));

            foreach (var key in keys)
            {
                while (await storage.HeadObjectAsync(Bucket, key, timeout.Token) != null)
                    await Task.Delay(100, timeout.Token);
            }
        }
    }
}
