using MassTransit;
using MassTransit.Courier.Contracts;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit.Activities.Files;
using Musify.Infrastructure.MassTransit.Activities.PlayLists;
using Musify.Infrastructure.MassTransit.Activities.Tracks;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Consumers;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    /// <summary>The routing slips that clean up after a failure or a deletion, run on an in-memory bus.</summary>
    public sealed class ProcessingFailureTests : IAsyncLifetime
    {
        const string Bucket = "musify-test";

        readonly IStorageService _storage = Substitute.For<IStorageService>();

        TestDatabase _database = null!;

        ServiceProvider _provider = null!;

        ITestHarness _harness = null!;

        CancellationToken Token => TestContext.Current.CancellationToken;

        public async ValueTask InitializeAsync()
        {
            _database = await TestDatabase.CreateAsync();

            var services = new ServiceCollection();
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            services.AddSingleton<IDatabase>(_database);
            services.AddSingleton(_storage);
            services.AddSingleton(new PlayListConfiguration());
            services.AddSingleton(new ApplicationStorageConfiguration { Bucket = Bucket });
            services.AddSingleton(new WorkerConfiguration());
            services.AddScoped<DeletePlayListRoutingSlipBuilder>();
            services.AddMassTransitTestHarness(registration =>
            {
                registration.SetKebabCaseEndpointNameFormatter();
                registration.AddConsumer<TrackProcessingFailedConsumer>();
                registration.AddConsumer<PlayListProcessingFailedConsumer>();
                registration.AddConsumer<DeletePlayListConsumer>();
                registration.AddConsumer<RoutingSlipCleanUpConsumer>();
                registration.AddExecuteActivity<MarkTrackAsFailedActivity, MarkTrackAsFailedArguments>();
                registration.AddExecuteActivity<MarkPlayListAsFailedActivity, MarkPlayListAsFailedArguments>();
                registration.AddExecuteActivity<MarkPlayListAsRemovingActivity, MarkPlayListAsRemovingArguments>();
                registration.AddExecuteActivity<DeletePlayListFromDbActivity, DeletePlayListFromDbArguments>();
                registration.AddExecuteActivity<RemoveFileFromBucketActivity, RemoveFileFromBucketArguments>();
            });

            _provider = services.BuildServiceProvider(validateScopes: true);
            _harness = _provider.GetRequiredService<ITestHarness>();
            _harness.TestTimeout = TimeSpan.FromSeconds(10);
            await _harness.Start();
        }

        public async ValueTask DisposeAsync()
        {
            await _provider.DisposeAsync();
            await _database.DisposeAsync();
        }

        async Task SeedAsync(params object[] entities)
        {
            _database.AddRange(entities);
            await _database.SaveChangesAsync(Token);
        }

        async Task PublishAndCompleteAsync<TEvent>(TEvent message)
            where TEvent : class
        {
            await _harness.Bus.Publish(message, Token);
            Assert.True(await _harness.Consumed.Any<RoutingSlipCompleted>(cancellationToken: Token));
        }

        Task AssertFileWasRemovedAsync(string key) => _storage.Received(1).RemoveFileAsync(Bucket, key, Arg.Any<CancellationToken>());

        [Fact]
        public async Task TrackProcessingFailed_MarksTheTrackAsFailedAndRemovesItsFiles()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, pictures: TestEntities.ProcessedPictures(), audio: TestEntities.PendingAudio());
            await SeedAsync(owner, track);

            await PublishAndCompleteAsync(new TrackProcessingFailed(track.Id, Bucket, "picture.png", "audio.mp3"));

            await using var reader = _database.OpenReader();
            var stored = await reader.Tracks.SingleAsync(Token);
            Assert.Equal(LifeCycleStatus.Failed, stored.LifeCycleStatus);
            Assert.Equal(ProcessingStatus.Completed, stored.Pictures.ProcessingStatus);
            Assert.Equal(ProcessingStatus.Failed, stored.Audio.TranscodeStatus);
            await AssertFileWasRemovedAsync("picture.png");
            await AssertFileWasRemovedAsync("audio.mp3");
        }

        [Fact]
        public async Task PlayListProcessingFailed_KeepsThePlayListWithoutItsPicture()
        {
            var owner = TestEntities.User();
            // Every size has the name of the original picture until it is processed.
            var playList = TestEntities.PlayList(owner.Id, pictures: new PlayListPictures
            {
                OriginalName = "original.png",
                SmallName = "original.png",
                MediumName = "original.png",
                LargeName = "original.png"
            });
            await SeedAsync(owner, playList);

            await PublishAndCompleteAsync(new PlayListProcessingFailed(playList.Id, Bucket, "picture.png"));

            await using var reader = _database.OpenReader();
            var stored = await reader.PlayLists.SingleAsync(Token);
            Assert.Equal(LifeCycleStatus.Active, stored.LifeCycleStatus);
            Assert.Null(stored.Pictures);
            await AssertFileWasRemovedAsync("picture.png");
        }

        [Fact]
        public async Task PlayListDeletion_RemovesEveryPictureAndThePlayList()
        {
            var routes = new PlayListConfiguration().Routes;
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            await PublishAndCompleteAsync(new DeletePlayListEvent(playList.Id, owner.Id));

            await using var reader = _database.OpenReader();
            Assert.Empty(await reader.PlayLists.ToListAsync(Token));
            await AssertFileWasRemovedAsync(routes.BuildOriginalPicturePath(owner.Id, "original.webp"));
            await AssertFileWasRemovedAsync(routes.BuildSmallPicturePath("small.webp"));
            await AssertFileWasRemovedAsync(routes.BuildMediumPicturePath("medium.webp"));
            await AssertFileWasRemovedAsync(routes.BuildLargePicturePath("large.webp"));
        }
    }
}
