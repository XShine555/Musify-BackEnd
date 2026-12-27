using MassTransit;
using MassTransit.Courier.Contracts;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Musify.Application.Contracts;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit.Activities.Pictures;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Logs;
using Musify.Infrastructure.Persistence;
using Musify.Infrastructure.Tests.TestSupport;
using Xunit;

namespace Musify.Infrastructure.Tests.Persistence
{
    /// <summary>Clients use UpdatedAt as the version of a cover, so it changes with the pictures of its resource.</summary>
    [Collection(InfrastructureCollection.Name)]
    public sealed class OwnedEntityAuditTests(InfrastructureTestFixture fixture) : IAsyncLifetime
    {
        static readonly DateTime _createdAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        static readonly DateTime _changedAt = _createdAt.AddHours(1);

        readonly FakeTimeProvider _clock = new FakeTimeProvider(_createdAt);

        readonly User _owner = TestEntities.User(DateTime.UtcNow.Ticks);

        Track _track = null!;

        Album _album = null!;

        PlayList _playList = null!;

        CancellationToken Token => TestContext.Current.CancellationToken;

        Database CreateDatabase() => new Database(
            new DatabaseConfiguration { ConnectionString = fixture.ConnectionString },
            new AuditableEntityInterceptor(_clock));

        public async ValueTask InitializeAsync()
        {
            _track = TestEntities.Track(_owner);
            _album = TestEntities.Album(_owner.Id);
            _playList = TestEntities.PlayList(_owner.Id);
            await using var database = CreateDatabase();
            database.AddRange(_owner, _track, _album, _playList);
            await database.SaveChangesAsync(Token);
            _clock.SetUtcNow(_changedAt);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        async Task ChangeAsync(Func<Database, Task> changeAsync)
        {
            await using var database = CreateDatabase();
            await changeAsync(database);
            await database.SaveChangesAsync(Token);
        }

        async Task AssertUpdatedAtAsync(DateTime track, DateTime album, DateTime playList)
        {
            await using var database = CreateDatabase();
            var storedTrack = await database.Tracks.SingleAsync(item => item.Id == _track.Id, Token);
            var storedAlbum = await database.Albums.SingleAsync(item => item.Id == _album.Id, Token);
            var storedPlayList = await database.PlayLists.SingleAsync(item => item.Id == _playList.Id, Token);

            Assert.Equal([track, album, playList], [storedTrack.UpdatedAt, storedAlbum.UpdatedAt, storedPlayList.UpdatedAt]);
            Assert.All(
                [storedTrack.CreatedAt, storedAlbum.CreatedAt, storedPlayList.CreatedAt],
                createdAt => Assert.Equal(_createdAt, createdAt));
        }

        [Fact]
        public async Task ModifiedPictureOrAudio_UpdatesOnlyItsOwner()
        {
            await ChangeAsync(async database =>
            {
                (await database.Tracks.SingleAsync(item => item.Id == _track.Id, Token)).Pictures.SmallName = "new.webp";
                await database.Albums.SingleAsync(item => item.Id == _album.Id, Token);
            });
            await AssertUpdatedAtAsync(_changedAt, _createdAt, _createdAt);

            var transcodedAt = _changedAt.AddHours(1);
            _clock.SetUtcNow(transcodedAt);
            await ChangeAsync(async database =>
                (await database.Tracks.SingleAsync(item => item.Id == _track.Id, Token)).Audio.FolderName = "new-folder");
            await AssertUpdatedAtAsync(transcodedAt, _createdAt, _createdAt);
        }

        [Fact]
        public async Task ReplacedRemovedAndFirstPictures_UpdateTheirOwner()
        {
            await ChangeAsync(async database =>
            {
                var album = await database.Albums.SingleAsync(item => item.Id == _album.Id, Token);
                album.Pictures = new CoverPictures
                {
                    OriginalName = "new.webp",
                    SmallName = "new.webp",
                    MediumName = "new.webp",
                    LargeName = "new.webp"
                };
                var playList = await database.PlayLists.SingleAsync(item => item.Id == _playList.Id, Token);
                playList.Pictures = null;
            });
            await AssertUpdatedAtAsync(_createdAt, _changedAt, _changedAt);

            var firstPictureAt = _changedAt.AddHours(1);
            _clock.SetUtcNow(firstPictureAt);
            await ChangeAsync(async database =>
                (await database.PlayLists.SingleAsync(item => item.Id == _playList.Id, Token)).Pictures =
                    TestEntities.PlayListPictures());
            await AssertUpdatedAtAsync(_createdAt, _changedAt, firstPictureAt);
        }

        [Fact]
        public async Task NothingChanged_KeepsTheDate()
        {
            await ChangeAsync(async database =>
            {
                var track = await database.Tracks.SingleAsync(item => item.Id == _track.Id, Token);
                track.Pictures.SmallName = $"{track.Pictures.SmallName}";
                await database.Albums.SingleAsync(item => item.Id == _album.Id, Token);
            });

            await AssertUpdatedAtAsync(_createdAt, _createdAt, _createdAt);
        }

        [Fact]
        public async Task DeletedOwner_IsDeletedWithItsPictures()
        {
            await ChangeAsync(async database =>
                database.Remove(await database.Albums.SingleAsync(item => item.Id == _album.Id, Token)));

            await using var database = CreateDatabase();
            Assert.False(await database.Albums.AnyAsync(item => item.Id == _album.Id, Token));
        }

        [Fact]
        public async Task PictureChangedByTheWorker_UpdatesTheAlbum()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddScoped<IDatabase>(_ => CreateDatabase());
            services.AddMassTransitTestHarness(registration =>
            {
                registration.SetKebabCaseEndpointNameFormatter();
                registration.AddActivity<ChangeAlbumPictureActivity, ChangeAlbumPictureArguments, ChangeAlbumPictureLog>();
            });
            await using var provider = services.BuildServiceProvider(validateScopes: true);
            var harness = provider.GetRequiredService<ITestHarness>();
            await harness.Start();

            var builder = new RoutingSlipBuilder(NewId.NextGuid());
            builder.AddVariable("small", "new-small.webp");
            builder.AddVariable("medium", "new-medium.webp");
            builder.AddVariable("large", "new-large.webp");
            builder.AddActivity(
                "ChangePicture",
                new Uri("queue:change-album-picture_execute"),
                new ChangeAlbumPictureArguments(_album.Id, "uploads/1/new-original.webp", "small", "medium", "large"));
            await harness.Bus.Execute(builder.Build());

            Assert.True(await harness.Published.Any<RoutingSlipCompleted>(Token));
            await AssertUpdatedAtAsync(_createdAt, _changedAt, _createdAt);
        }
    }
}
