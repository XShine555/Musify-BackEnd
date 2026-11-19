using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using DotNet.Testcontainers.Builders;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit;
using Musify.Infrastructure.MassTransit.Sagas;
using Musify.Infrastructure.Persistence;
using Musify.Infrastructure.Services;
using Musify.Infrastructure.Tests.TestSupport;
using NSubstitute;
using SkiaSharp;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    [Collection(InfrastructureCollection.Name)]
    public sealed class RabbitMqProcessingTests(InfrastructureTestFixture fixture)
    {
        [Fact]
        public async Task ProductionRegistration_ProcessesRetriesFailuresAndFolderDeletion()
        {
            await using var rabbit = new ContainerBuilder("rabbitmq:4-management-alpine")
                .WithEnvironment("RABBITMQ_DEFAULT_USER", "musify-test")
                .WithEnvironment("RABBITMQ_DEFAULT_PASS", "musify-test-password")
                .WithPortBinding(5672, assignRandomHostPort: true)
                .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server startup complete"))
                .Build();
            await rabbit.StartAsync(TestContext.Current.CancellationToken);

            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(directory);
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = fixture.ConnectionString,
                ["MassTransit:Address"] = $"rabbitmq://{rabbit.Hostname}:{rabbit.GetMappedPublicPort(5672)}",
                ["MassTransit:Username"] = "musify-test",
                ["MassTransit:Password"] = "musify-test-password",
                ["Workers:Routes:TemporaryFilesDirectory"] = directory
            }).Build();

            using var s3 = new TransientCopyFailureS3Client(fixture.S3ServiceUrl);

            using var host = new HostBuilder().ConfigureServices(services =>
            {
                services.AddLogging(logging => logging.AddConsole().SetMinimumLevel(LogLevel.Warning));
                services.AddSingleton(new ApplicationStorageConfiguration { Bucket = InfrastructureTestFixture.S3Bucket });
                services.AddSingleton(new TrackConfiguration());
                services.AddSingleton(new PlayListConfiguration());
                services.AddSingleton(new InfrastructureStorageConfiguration
                {
                    Address = fixture.S3ServiceUrl,
                    AccessKey = InfrastructureTestFixture.S3AccessKey,
                    SecretAccessKey = InfrastructureTestFixture.S3SecretKey,
                    ForcePathStyle = true,
                    UseHttp = true
                });
                services.AddSingleton<IAmazonS3>(s3);
                services.AddScoped<IStorageService, StorageService>();
                services.AddPictureService(configuration);
                services.AddSingleton(Substitute.For<IAudioTranscoderService>());
                services.AddHttpClient();
                services.AddDatabase(configuration);
                services.AddMassTransitConsumers(configuration);
                services.AddScoped<IEventBus, MassTransitEventBus>();
                services.Configure<MassTransitHostOptions>(options => options.WaitUntilStarted = true);
            }).Build();

            try
            {
                await host.StartAsync(TestContext.Current.CancellationToken);

                var succeeded = await PublishAlbumAsync(host.Services, uploadSource: true);
                await WaitForAlbumAsync(succeeded, expectFailure: false);
                Assert.Equal(2, s3.CopyAttempts);

                var failed = await PublishAlbumAsync(host.Services, uploadSource: false);
                await WaitForAlbumAsync(failed, expectFailure: true);
                Assert.Equal(3, s3.CopyAttempts);

                await VerifyTrackDeletionAsync(host.Services);
            }
            finally
            {
                await host.StopAsync(TimeSpan.FromSeconds(30));
                Directory.Delete(directory, recursive: true);
            }
        }

        async Task<Guid> PublishAlbumAsync(IServiceProvider services, bool uploadSource)
        {
            await using var scope = services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var storage = scope.ServiceProvider.GetRequiredService<IStorageService>();
            var user = TestEntities.User(DateTime.UtcNow.Ticks);
            var album = TestEntities.Album(user.Id);
            var prefix = $"queue-tests/{album.Id}";
            var sourceKey = $"{prefix}/source.png";
            var intent = new UploadIntent
            {
                CreatedAt = DateTime.UtcNow,
                UserId = user.Id,
                Bucket = InfrastructureTestFixture.S3Bucket,
                Key = sourceKey,
                ObjectName = "source.png",
                ContentType = "image/png",
                Purpose = UploadIntentPurpose.AlbumPicture,
                ExpiresAt = DateTime.UtcNow.AddHours(1)
            };

            if (uploadSource)
            {
                using var image = new SKBitmap(32, 32);
                image.Erase(SKColors.Transparent);
                await using var source = new MemoryStream();
                Assert.True(image.Encode(source, SKEncodedImageFormat.Png, quality: 100));
                source.Position = 0;
                await storage.UploadFileAsync(source, "image/png", intent.Bucket, sourceKey, TestContext.Current.CancellationToken);
            }

            database.Users.Add(user);
            database.Albums.Add(album);
            database.UploadIntents.Add(intent);
            var size = new ImageSize($"{prefix}/resized", 16, 16);
            await scope.ServiceProvider.GetRequiredService<IEventBus>().PublishAsync(
                new CreateAlbumResourcesEvent(album.Id, intent.Id, intent.Bucket, sourceKey,
                    $"{prefix}/original.png", size, size, size), TestContext.Current.CancellationToken);

            await using (var observer = fixture.CreateDatabase())
            {
                Assert.False(await observer.Albums.AnyAsync(entity => entity.Id == album.Id, TestContext.Current.CancellationToken));
            }

            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
            return album.Id;
        }

        async Task WaitForAlbumAsync(Guid albumId, bool expectFailure)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            await using var database = fixture.CreateDatabase();

            while (true)
            {
                var album = await database.Albums.AsNoTracking().SingleAsync(entity => entity.Id == albumId, timeout.Token);
                var saga = await database.Set<AlbumProcessingState>().AsNoTracking()
                    .SingleOrDefaultAsync(state => state.CorrelationId == albumId, timeout.Token);

                if (expectFailure && album.LifeCycleStatus == LifeCycleStatus.Failed && saga?.CurrentState == "Failed")
                {
                    return;
                }

                if (!expectFailure && album.Pictures != null && album.Pictures.SmallName != "small.webp" && saga == null)
                {
                    Assert.EndsWith(".webp", album.Pictures.SmallName);
                    return;
                }

                await Task.Delay(100, timeout.Token);
            }
        }

        async Task VerifyTrackDeletionAsync(IServiceProvider services)
        {
            await using var scope = services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var storage = scope.ServiceProvider.GetRequiredService<IStorageService>();
            var user = TestEntities.User(DateTime.UtcNow.Ticks);
            var track = TestEntities.Track(user, audio: TestEntities.ProcessedAudio(Guid.NewGuid().ToString()));
            Assert.NotNull(track.Audio.FolderName);
            var folderKey = new TrackConfiguration().Routes.BuildProcessedAudioPath(track.Audio.FolderName);
            var audioKey = $"{folderKey}/audio.m4a";
            await using var audio = new MemoryStream("test-audio"u8.ToArray());
            await storage.UploadFileAsync(audio, "audio/mp4", InfrastructureTestFixture.S3Bucket, audioKey,
                TestContext.Current.CancellationToken);

            database.Users.Add(user);
            database.Tracks.Add(track);
            await scope.ServiceProvider.GetRequiredService<IEventBus>().PublishAsync(
                new DeleteTrackEvent(track.Id, user.Id), TestContext.Current.CancellationToken);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            await using var observer = fixture.CreateDatabase();
            while (await observer.Tracks.AnyAsync(entity => entity.Id == track.Id, timeout.Token))
            {
                await Task.Delay(100, timeout.Token);
            }

            Assert.Null(await storage.HeadObjectAsync(InfrastructureTestFixture.S3Bucket, audioKey, timeout.Token));
        }

        // Only the first copy fails synthetically; subsequent requests use the real test S3 service.
        sealed class TransientCopyFailureS3Client(string serviceUrl)
            : AmazonS3Client(InfrastructureTestFixture.S3AccessKey, InfrastructureTestFixture.S3SecretKey,
                new AmazonS3Config { ServiceURL = serviceUrl, ForcePathStyle = true, UseHttp = true })
        {
            int _copyAttempts;

            public int CopyAttempts => Volatile.Read(ref _copyAttempts);

            public override Task<CopyObjectResponse> CopyObjectAsync(CopyObjectRequest request, CancellationToken cancellationToken)
            {
                if (Interlocked.Increment(ref _copyAttempts) == 1)
                {
                    throw new AmazonS3Exception("Transient test failure.", ErrorType.Receiver,
                        "ServiceUnavailable", "test-request", HttpStatusCode.ServiceUnavailable);
                }

                return base.CopyObjectAsync(request, cancellationToken);
            }
        }
    }
}
