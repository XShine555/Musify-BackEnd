using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Responses;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Listening;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackAutoplayTests : HandlerTestBase
    {
        const long UserId = 1;

        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly Guid _deviceId = Guid.NewGuid();

        long _version;

        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task<Track[]> SeedTracksAsync(int count, params Genre[] genres)
        {
            var owner = await Database.Users.SingleOrDefaultAsync(user => user.Id == UserId, Token)
                ?? TestEntities.User(UserId);
            var tracks = Enumerable.Range(0, count)
                .Select(index => TestEntities.Track(owner, $"{string.Join('-', genres)} {index}", tags: genres))
                .ToArray();

            Database.AddRange(tracks);
            await Database.SaveChangesAsync(Token);

            return tracks;
        }

        async Task<PlayBackSnapShot> ExecuteAsync(PlayBackOperation operation, bool autoplayEnabled = true)
        {
            var configuration = TestConfigurations.PlayBack(autoplayEnabled: autoplayEnabled);
            var command = new PlayBackCommand(Guid.NewGuid(), _version, _deviceId, operation);

            Database.ChangeTracker.Clear();
            (await PlayBackTestServices.CreateExecutor(Database, _eventBus, configuration)
                .ExecuteAsync(UserId, command, Token)).AssertSuccess();

            var snapshot = await PlayBackTestServices.CreateSnapshotReader(Database).GetAsync(UserId, Token);
            _version = snapshot.Version;

            return snapshot;
        }

        Task<PlayBackSnapShot> StartTrackAsync(Track track) =>
            ExecuteAsync(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart(), Shuffle: false));

        Task<PlayBackSnapShot> NextAsync(PlayBackSnapShot snapshot) =>
            ExecuteAsync(new NextPlayBackOperation(snapshot.State.CurrentEntryId.GetValueOrDefault()));

        static QueueEntry Current(PlayBackSnapShot snapshot) =>
            snapshot.State.Items.Single(entry => entry.Id == snapshot.State.CurrentEntryId);

        static QueueEntry[] Upcoming(PlayBackSnapShot snapshot) =>
            snapshot.State.Items.Skip(snapshot.State.FindEntryIndex(snapshot.State.CurrentEntryId) + 1).ToArray();

        [Fact]
        public async Task Start_WithASingleTrack_AppendsOneBatchOfOtherTracks()
        {
            var tracks = await SeedTracksAsync(40, Genre.Pop);

            var snapshot = await StartTrackAsync(tracks[0]);

            var upcoming = Upcoming(snapshot);
            Assert.Equal(20, upcoming.Length);
            Assert.All(upcoming, entry => Assert.Equal(PlayBackQueueSection.Autoplay, entry.Section));
            Assert.DoesNotContain(upcoming, entry => entry.TrackId == tracks[0].Id);
            Assert.Equal(20, upcoming.DistinctBy(entry => entry.TrackId).Count());
            Assert.Equal(tracks[0].Title, snapshot.ContextTitle);
        }

        [Fact]
        public async Task Autoplay_PlaysTheWholeCatalogBeforeRepeating_AndThenContinues()
        {
            var tracks = await SeedTracksAsync(60, Genre.Rock);
            var snapshot = await StartTrackAsync(tracks[0]);
            var playedTrackIds = new List<Guid> { Current(snapshot).TrackId };

            for (var step = 0; step < 200; step++)
            {
                snapshot = await NextAsync(snapshot);
                Assert.True(snapshot.State.IsPlaying);
                playedTrackIds.Add(Current(snapshot).TrackId);
            }

            Assert.Equal(60, playedTrackIds.Take(60).Distinct().Count());
            Assert.All(
                playedTrackIds.Zip(playedTrackIds.Skip(1)),
                pair => Assert.NotEqual(pair.First, pair.Second));
            Assert.InRange(snapshot.State.Items.Count, 1, 90);
        }

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(5)]
        public async Task Autoplay_KeepsPlayingWithAVerySmallCatalog(int trackCount)
        {
            var tracks = await SeedTracksAsync(trackCount);
            var snapshot = await StartTrackAsync(tracks[0]);

            for (var step = 0; step < 30; step++)
            {
                var previousTrackId = Current(snapshot).TrackId;
                snapshot = await NextAsync(snapshot);
                Assert.True(snapshot.State.IsPlaying);
                Assert.NotEqual(previousTrackId, Current(snapshot).TrackId);
            }
        }

        [Fact]
        public async Task Autoplay_StopsWhenNoOtherTrackIsPlayable()
        {
            var tracks = await SeedTracksAsync(1);
            var snapshot = await StartTrackAsync(tracks[0]);

            snapshot = await NextAsync(snapshot);

            Assert.False(snapshot.State.IsPlaying);
            Assert.Single(snapshot.State.Items);
        }

        [Fact]
        public async Task Autoplay_StartsOnlyWhenTheContextIsAboutToEnd()
        {
            var tracks = await SeedTracksAsync(40);
            var context = new SelectionPlayBackContext(tracks.Take(15).Select(track => track.Id).ToArray());

            var snapshot = await ExecuteAsync(new StartPlayBackOperation(context, new BeginningPlayBackStart(), Shuffle: false));
            Assert.Equal(14, Upcoming(snapshot).Length);

            for (var step = 0; step < 6; step++)
            {
                snapshot = await NextAsync(snapshot);
            }

            var upcoming = Upcoming(snapshot);
            Assert.Equal(8, upcoming.Count(entry => entry.Section == PlayBackQueueSection.Context));
            Assert.Equal(20, upcoming.Count(entry => entry.Section == PlayBackQueueSection.Autoplay));
        }

        [Fact]
        public async Task Autoplay_PrefersTheGenreOfTheContext()
        {
            await SeedTracksAsync(60, Genre.Classical);
            var metalTracks = await SeedTracksAsync(21, Genre.Metal);

            var snapshot = await StartTrackAsync(metalTracks[0]);

            var metalIds = metalTracks.Select(track => track.Id).ToHashSet();
            Assert.All(Upcoming(snapshot), entry => Assert.Contains(entry.TrackId, metalIds));
        }

        [Fact]
        public async Task Autoplay_FallsBackToTheGenresTheUserLikes_WhenTheContextHasNone()
        {
            var untagged = await SeedTracksAsync(1);
            await SeedTracksAsync(60, Genre.Classical);
            var jazzTracks = await SeedTracksAsync(30, Genre.Jazz);
            await SeedAsync(new TrackLike { UserId = UserId, TrackId = jazzTracks[0].Id, CreatedAt = TestClock.Now });

            var snapshot = await StartTrackAsync(untagged[0]);

            var jazzIds = jazzTracks.Select(track => track.Id).ToHashSet();
            var jazzCount = Upcoming(snapshot).Count(entry => jazzIds.Contains(entry.TrackId));
            Assert.InRange(jazzCount, 14, 20);
        }

        [Fact]
        public async Task Autoplay_AvoidsLongRunsOfOneArtist()
        {
            var otherOwner = TestEntities.User(2, "other");
            var tracks = await SeedTracksAsync(30, Genre.Pop);
            await SeedAsync(Enumerable.Range(0, 30)
                .Select(index => (object)TestEntities.Track(otherOwner, $"Other {index}", tags: [Genre.Pop]))
                .ToArray());

            var snapshot = await StartTrackAsync(tracks[0]);

            var ownIds = tracks.Select(track => track.Id).ToHashSet();
            var isOwn = Upcoming(snapshot).Select(entry => ownIds.Contains(entry.TrackId)).ToArray();
            Assert.DoesNotContain(
                Enumerable.Range(0, isOwn.Length - 2),
                index => isOwn[index] == isOwn[index + 1] && isOwn[index] == isOwn[index + 2]);
        }

        [Fact]
        public async Task RemovedSuggestion_IsNotSuggestedAgainInTheSameRound()
        {
            var tracks = await SeedTracksAsync(45);
            var snapshot = await StartTrackAsync(tracks[0]);
            var removed = Upcoming(snapshot)[0];
            snapshot = await ExecuteAsync(new RemovePlayBackOperation(removed.Id));

            for (var step = 0; step < 25; step++)
            {
                snapshot = await NextAsync(snapshot);
                Assert.DoesNotContain(snapshot.State.Items, entry => entry.TrackId == removed.TrackId);
            }
        }

        [Fact]
        public async Task Start_ForgetsPreviousSuggestions()
        {
            var tracks = await SeedTracksAsync(22);
            await StartTrackAsync(tracks[0]);

            var snapshot = await StartTrackAsync(tracks[1]);

            Assert.Equal(20, Upcoming(snapshot).Length);
            Assert.Equal(20, await Database.PlayBackAutoplayTracks.CountAsync(Token));
        }

        [Fact]
        public async Task Setting_TurnsAutoplayOffAndOn_AndSurvivesANewStart()
        {
            var tracks = await SeedTracksAsync(30);
            await StartTrackAsync(tracks[0]);

            var disabled = await ExecuteAsync(new SettingsPlayBackOperation([new AutoplayPlayBackSetting(Autoplay: false)]));
            Assert.Empty(Upcoming(disabled));

            var restarted = await StartTrackAsync(tracks[1]);
            Assert.False(restarted.State.IsAutoplayEnabled);
            Assert.Empty(Upcoming(restarted));

            var enabled = await ExecuteAsync(new SettingsPlayBackOperation([new AutoplayPlayBackSetting(Autoplay: true)]));
            Assert.Equal(20, Upcoming(enabled).Length);
        }

        [Fact]
        public async Task ServerSwitch_DisablesAutoplay()
        {
            var tracks = await SeedTracksAsync(30);

            var snapshot = await ExecuteAsync(
                new StartPlayBackOperation(new TrackPlayBackContext(tracks[0].Id), new BeginningPlayBackStart(), Shuffle: false),
                autoplayEnabled: false);

            Assert.Empty(Upcoming(snapshot));
        }

        [Fact]
        public async Task SessionThatStoppedAtItsLastEntry_ContinuesOnNext()
        {
            var tracks = await SeedTracksAsync(30);
            var stopped = await ExecuteAsync(
                new StartPlayBackOperation(new TrackPlayBackContext(tracks[0].Id), new BeginningPlayBackStart(), Shuffle: false),
                autoplayEnabled: false);

            var continued = await NextAsync(stopped);

            Assert.True(continued.State.IsPlaying);
            Assert.NotEqual(tracks[0].Id, Current(continued).TrackId);
        }

        [Fact]
        public async Task Autoplay_SkipsTracksThatCannotBePlayed()
        {
            var tracks = await SeedTracksAsync(25);
            var owner = await Database.Users.SingleAsync(Token);
            var pending = TestEntities.Track(owner, "Pending", audio: TestEntities.PendingAudio());
            var removing = TestEntities.Track(owner, "Removing", lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(pending, removing);

            var snapshot = await StartTrackAsync(tracks[0]);

            Assert.DoesNotContain(snapshot.State.Items, entry => entry.TrackId == pending.Id || entry.TrackId == removing.Id);
        }

        [Fact]
        public async Task Selection_LeavesOutUnavailableTracks()
        {
            var tracks = await SeedTracksAsync(3);
            tracks[1].LifeCycleStatus = LifeCycleStatus.Removing;
            await Database.SaveChangesAsync(Token);

            var snapshot = await ExecuteAsync(
                new StartPlayBackOperation(
                    new SelectionPlayBackContext(tracks.Select(track => track.Id).ToArray()),
                    new TrackPlayBackStart(tracks[2].Id), Shuffle: false),
                autoplayEnabled: false);

            Assert.Equal([tracks[0].Id, tracks[2].Id], snapshot.State.Items.Select(entry => entry.TrackId));
            Assert.Null(snapshot.ContextTitle);
        }

        [Fact]
        public async Task ContextTitle_IsHiddenWhenThePlayListIsNoLongerVisible()
        {
            var tracks = await SeedTracksAsync(2);
            var playList = TestEntities.PlayList(UserId);
            await SeedAsync(
                playList,
                new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playList.Id, TrackId = tracks[0].Id, Position = 0 });

            var visible = await ExecuteAsync(new StartPlayBackOperation(
                new PlayListPlayBackContext(playList.Id),
                new BeginningPlayBackStart(), Shuffle: false));
            Assert.Equal(playList.Name, visible.ContextTitle);

            var stored = await Database.PlayLists.SingleAsync(Token);
            stored.LifeCycleStatus = LifeCycleStatus.Removing;
            await Database.SaveChangesAsync(Token);

            var hidden = await PlayBackTestServices.CreateSnapshotReader(Database).GetAsync(UserId, Token);
            Assert.Null(hidden.ContextTitle);
        }

        [Fact]
        public async Task Autoplay_RepeatsASmallCatalog_WhenAQueuedTrackWasDeleted()
        {
            var tracks = await SeedTracksAsync(4);
            var snapshot = await StartTrackAsync(tracks[0]);
            await Database.Tracks.Where(track => track.Id == tracks[0].Id).ExecuteDeleteAsync(Token);

            snapshot = await NextAsync(snapshot);

            Assert.True(snapshot.State.IsPlaying);
            Assert.DoesNotContain(tracks[0].Id, await Database.PlayBackAutoplayTracks.Select(track => track.TrackId).ToListAsync(Token));
        }
    }
}
