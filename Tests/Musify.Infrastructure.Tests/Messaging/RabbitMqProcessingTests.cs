using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Uploads;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Sagas;
using Musify.Infrastructure.Persistence;
using Musify.Infrastructure.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    [Collection(InfrastructureCollection.Name)]
    public sealed class RabbitMqProcessingTests(InfrastructureTestFixture fixture, WorkerHostFixture worker)
        : IClassFixture<WorkerHostFixture>
    {
        static readonly TimeSpan _processingTimeout = TimeSpan.FromMinutes(1);

        readonly Guid _albumId = Guid.NewGuid();

        string SourceKey => $"queue-tests/{_albumId}/source.png";

        async Task UploadSourceAsync()
        {
            await using var scope = worker.Services.CreateAsyncScope();
            var storage = scope.ServiceProvider.GetRequiredService<IStorageService>();
            using var image = new SKBitmap(32, 32);
            image.Erase(SKColors.Transparent);
            await using var source = new MemoryStream();
            Assert.True(image.Encode(source, SKEncodedImageFormat.Png, quality: 100));
            source.Position = 0;
            await storage.UploadFileAsync(
                source, "image/png", InfrastructureTestFixture.S3Bucket, SourceKey, TestContext.Current.CancellationToken);
        }

        async Task CreateAlbumAsync()
        {
            await using var scope = worker.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var user = TestEntities.User(Random.Shared.NextInt64(1, long.MaxValue));
            // A new album has the name of its original picture in every size until it is processed.
            var album = TestEntities.Album(user.Id, pictures: new AlbumPictures
            {
                OriginalName = "original.png",
                SmallName = "original.png",
                MediumName = "original.png",
                LargeName = "original.png"
            });
            album.Id = _albumId;
            var intent = TestEntities.UploadIntent(
                user.Id,
                UploadIntentPurpose.AlbumPicture,
                InfrastructureTestFixture.S3Bucket,
                SourceKey,
                "source.png",
                "image/png");
            database.AddRange(user, album, intent);

            var size = new ImageSize($"queue-tests/{_albumId}/resized", 16, 16);
            await scope.ServiceProvider.GetRequiredService<IEventBus>().PublishAsync(
                new CreateAlbumResourcesEvent(
                    _albumId, intent.Id, intent.Bucket, SourceKey, $"queue-tests/{_albumId}/original.png", size, size, size),
                TestContext.Current.CancellationToken);

            await using (var observer = fixture.CreateDatabase())
            {
                Assert.False(await observer.Albums.AnyAsync(item => item.Id == _albumId, TestContext.Current.CancellationToken));
            }

            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // The worker runs on its own, so the only signal of its progress is the database.
        async Task WaitUntilAsync(Func<Database, CancellationToken, Task<bool>> isDone)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(_processingTimeout);
            await using var database = fixture.CreateDatabase();

            while (!await isDone(database, timeout.Token))
            {
                await Task.Delay(100, timeout.Token);
            }
        }

        Task WaitUntilWorkflowEndsAsync() =>
            WaitUntilAsync(async (database, cancellationToken) =>
                await database.Albums.AnyAsync(
                    album => album.Id == _albumId && album.Pictures != null && album.Pictures.SmallName != "original.png",
                    cancellationToken)
                && !await database.Set<AlbumProcessingState>().AnyAsync(state => state.CorrelationId == _albumId, cancellationToken));

        async Task<Album> ReadAlbumAsync()
        {
            await using var database = fixture.CreateDatabase();
            return await database.Albums.SingleAsync(album => album.Id == _albumId, TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task UploadedPicture_IsProcessedInOneAttempt()
        {
            await UploadSourceAsync();

            await CreateAlbumAsync();
            await WaitUntilWorkflowEndsAsync();

            var album = await ReadAlbumAsync();
            Assert.Equal(LifeCycleStatus.Active, album.LifeCycleStatus);
            Assert.EndsWith(".webp", album.Pictures?.SmallName, StringComparison.Ordinal);
            Assert.Equal(1, worker.S3.GetCopyAttempts(SourceKey));
        }

        [Fact]
        public async Task TransientStorageFailure_IsRetried()
        {
            await UploadSourceAsync();
            worker.S3.FailFirstCopyOf(SourceKey);

            await CreateAlbumAsync();
            await WaitUntilWorkflowEndsAsync();

            Assert.Equal(2, worker.S3.GetCopyAttempts(SourceKey));
        }

        [Fact]
        public async Task MissingUpload_LeavesTheAlbumWithoutPicturesWithoutRetrying()
        {
            await CreateAlbumAsync();
            await WaitUntilAsync((database, cancellationToken) => database.Albums.AnyAsync(
                album => album.Id == _albumId && album.Pictures == null, cancellationToken));

            await using var database = fixture.CreateDatabase();
            var saga = await database.Set<AlbumProcessingState>()
                .SingleAsync(state => state.CorrelationId == _albumId, TestContext.Current.CancellationToken);
            Assert.Equal("Failed", saga.CurrentState);
            Assert.Equal(1, worker.S3.GetCopyAttempts(SourceKey));
        }

        [Fact]
        public async Task TrackDeletion_RemovesTheTrackAndItsProcessedFolder()
        {
            await using var scope = worker.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var storage = scope.ServiceProvider.GetRequiredService<IStorageService>();
            var user = TestEntities.User(Random.Shared.NextInt64(1, long.MaxValue));
            var folderName = Guid.NewGuid().ToString();
            var track = TestEntities.Track(user, audio: TestEntities.ProcessedAudio(folderName));
            var audioKey = $"{new TrackConfiguration().Routes.BuildProcessedAudioPath(folderName)}/audio.m4a";
            await using var audio = new MemoryStream("test-audio"u8.ToArray());
            await storage.UploadFileAsync(
                audio, "audio/mp4", InfrastructureTestFixture.S3Bucket, audioKey, TestContext.Current.CancellationToken);

            database.AddRange(user, track);
            await scope.ServiceProvider.GetRequiredService<IEventBus>().PublishAsync(
                new DeleteTrackEvent(track.Id, user.Id), TestContext.Current.CancellationToken);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
            await WaitUntilAsync(async (observer, cancellationToken) =>
                !await observer.Tracks.AnyAsync(entity => entity.Id == track.Id, cancellationToken));

            Assert.Null(await storage.HeadObjectAsync(
                InfrastructureTestFixture.S3Bucket, audioKey, TestContext.Current.CancellationToken));
        }
    }
}
