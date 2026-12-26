using MassTransit;
using MassTransit.Courier.Contracts;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit.Activities.Albums;
using Musify.Infrastructure.MassTransit.Activities.Pictures;
using Musify.Infrastructure.MassTransit.Activities.PlayLists;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Logs;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class ReplacedPictureTests : IAsyncLifetime
    {
        const string NewOriginalKey = "uploads/1/Pictures/new-original.webp";

        const string PreviousOriginalKey = "uploads/77/Pictures/original.webp";

        readonly User _owner = TestEntities.User();

        TestDatabase _database = null!;

        ServiceProvider _provider = null!;

        ITestHarness _harness = null!;

        CancellationToken Token => TestContext.Current.CancellationToken;

        public async ValueTask InitializeAsync()
        {
            _database = await TestDatabase.CreateAsync();
            _database.Users.Add(_owner);

            var services = new ServiceCollection();
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            services.AddSingleton<IDatabase>(_database);
            services.AddMassTransitTestHarness(registration =>
            {
                registration.SetKebabCaseEndpointNameFormatter();
                registration.AddActivity<ChangeTrackPictureActivity, ChangeTrackPictureArguments, ChangeTrackPictureLog>();
                registration.AddActivity<ChangeAlbumPictureActivity, ChangeAlbumPictureArguments, ChangeAlbumPictureLog>();
                registration.AddActivity<ChangePlayListPictureActivity, ChangePlayListPictureArguments, ChangePlayListPictureLog>();
                registration.AddExecuteActivity<MarkAlbumAsFailedActivity, MarkAlbumAsFailedArguments>();
                registration.AddExecuteActivity<MarkPlayListAsFailedActivity, MarkPlayListAsFailedArguments>();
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

        async Task SeedAsync(object entity)
        {
            _database.Add(entity);
            await _database.SaveChangesAsync(Token);
            _database.ChangeTracker.Clear();
        }

        Task ChangeTrackPictureAsync(Guid trackId) => ExecuteAsync(
            "change-track-picture",
            new ChangeTrackPictureArguments(trackId, NewOriginalKey, "small", "medium", "large"));

        Task ChangeAlbumPictureAsync(Guid albumId) => ExecuteAsync(
            "change-album-picture",
            new ChangeAlbumPictureArguments(albumId, NewOriginalKey, "small", "medium", "large"));

        Task ChangePlayListPictureAsync(Guid playListId) => ExecuteAsync(
            "change-play-list-picture",
            new ChangePlayListPictureArguments(playListId, NewOriginalKey, "small", "medium", "large"));

        async Task ExecuteAsync(string endpointName, object arguments)
        {
            var builder = new RoutingSlipBuilder(NewId.NextGuid());
            builder.AddVariable("small", "new-small.webp");
            builder.AddVariable("medium", "new-medium.webp");
            builder.AddVariable("large", "new-large.webp");
            builder.AddActivity("Activity", new Uri($"queue:{endpointName}_execute"), arguments);
            var slip = builder.Build();
            await _harness.Bus.Execute(slip);

            var completed = _harness.Published.Any<RoutingSlipCompleted>(
                message => message.Context.Message.TrackingNumber == slip.TrackingNumber, Token);
            var faulted = _harness.Published.Any<RoutingSlipFaulted>(
                message => message.Context.Message.TrackingNumber == slip.TrackingNumber, Token);
            await Task.WhenAny(completed, faulted);
            _database.ChangeTracker.Clear();
        }

        DeletePicturesEvent[] PublishedDeletions() =>
            _harness.Published.Select<DeletePicturesEvent>(Token).Select(message => message.Context.Message).ToArray();

        DeletePicturesEvent CreateExpectedDeletion(UploadIntentPurpose purpose) => new DeletePicturesEvent(
            purpose, _owner.Id, PreviousOriginalKey, "original.webp", "small.webp", "medium.webp", "large.webp");

        [Fact]
        public async Task ReplacedTrackPicture_IsRequestedToBeDeleted()
        {
            var track = TestEntities.Track(_owner);
            track.Pictures.OriginalKey = PreviousOriginalKey;
            await SeedAsync(track);

            await ChangeTrackPictureAsync(track.Id);

            Assert.Equal([CreateExpectedDeletion(UploadIntentPurpose.TrackPicture)], PublishedDeletions());
            Assert.Equal(NewOriginalKey, (await _database.Tracks.SingleAsync(Token)).Pictures.OriginalKey);
        }

        [Fact]
        public async Task ReplacedAlbumPicture_IsRequestedToBeDeleted()
        {
            var album = TestEntities.Album(_owner.Id);
            Assert.NotNull(album.Pictures);
            album.Pictures.OriginalKey = PreviousOriginalKey;
            await SeedAsync(album);

            await ChangeAlbumPictureAsync(album.Id);

            Assert.Equal([CreateExpectedDeletion(UploadIntentPurpose.AlbumPicture)], PublishedDeletions());
            Assert.Equal(NewOriginalKey, (await _database.Albums.SingleAsync(Token)).Pictures?.OriginalKey);
        }

        [Fact]
        public async Task ReplacedPlayListPicture_IsRequestedToBeDeleted()
        {
            var playList = TestEntities.PlayList(_owner.Id);
            Assert.NotNull(playList.Pictures);
            playList.Pictures.OriginalKey = PreviousOriginalKey;
            await SeedAsync(playList);

            await ChangePlayListPictureAsync(playList.Id);

            Assert.Equal([CreateExpectedDeletion(UploadIntentPurpose.PlayListPicture)], PublishedDeletions());
            Assert.Equal(NewOriginalKey, (await _database.PlayLists.SingleAsync(Token)).Pictures?.OriginalKey);
        }

        [Fact]
        public async Task PictureOfACreation_OrASecondDelivery_DeletesNothing()
        {
            var track = TestEntities.Track(_owner);
            track.Pictures.OriginalName = "new-original.webp";
            await SeedAsync(track);
            var album = TestEntities.Album(_owner.Id);
            Assert.NotNull(album.Pictures);
            album.Pictures.OriginalName = "new-original.webp";
            await SeedAsync(album);
            var playList = TestEntities.PlayList(_owner.Id);
            playList.Pictures = null;
            await SeedAsync(playList);

            await ChangeTrackPictureAsync(track.Id);
            await ChangeAlbumPictureAsync(album.Id);
            await ChangePlayListPictureAsync(playList.Id);
            await ChangePlayListPictureAsync(playList.Id);

            Assert.Empty(PublishedDeletions());
            Assert.Equal("new-small.webp", (await _database.PlayLists.SingleAsync(Token)).Pictures?.SmallName);
        }

        [Fact]
        public async Task ResourceBeingRemoved_KeepsThePictureItsDeletionAlreadyListed()
        {
            var track = TestEntities.Track(_owner, lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(track);
            var playList = TestEntities.PlayList(_owner.Id, lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(playList);

            await ChangeTrackPictureAsync(track.Id);
            await ChangePlayListPictureAsync(playList.Id);

            Assert.Equal("small.webp", (await _database.Tracks.SingleAsync(Token)).Pictures.SmallName);
            Assert.Equal("small.webp", (await _database.PlayLists.SingleAsync(Token)).Pictures?.SmallName);
            Assert.Empty(PublishedDeletions());
        }

        [Theory]
        [InlineData("cover.webp", false)]
        [InlineData("processed-small.webp", true)]
        public async Task FailedCreationPicture_LeavesTheResourceActiveAndKeepsALaterPicture(string smallName, bool keepsPicture)
        {
            var album = TestEntities.Album(_owner.Id, pictures: new AlbumPictures
            {
                OriginalName = "cover.webp",
                SmallName = smallName,
                MediumName = smallName,
                LargeName = smallName
            });
            await SeedAsync(album);
            var playList = TestEntities.PlayList(_owner.Id, pictures: new PlayListPictures
            {
                OriginalName = "cover.webp",
                SmallName = smallName,
                MediumName = smallName,
                LargeName = smallName
            });
            await SeedAsync(playList);

            await ExecuteAsync("mark-album-as-failed", new MarkAlbumAsFailedArguments(album.Id));
            await ExecuteAsync("mark-play-list-as-failed", new MarkPlayListAsFailedArguments(playList.Id));

            var storedAlbum = await _database.Albums.SingleAsync(Token);
            Assert.Equal(LifeCycleStatus.Active, storedAlbum.LifeCycleStatus);
            Assert.Equal(keepsPicture, storedAlbum.Pictures != null);
            var storedPlayList = await _database.PlayLists.SingleAsync(Token);
            Assert.Equal(LifeCycleStatus.Active, storedPlayList.LifeCycleStatus);
            Assert.Equal(keepsPicture, storedPlayList.Pictures != null);
        }
    }
}
