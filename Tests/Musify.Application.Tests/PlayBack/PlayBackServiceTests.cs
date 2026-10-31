using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Services;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackServiceTests : HandlerTestBase
    {
        readonly Guid deviceId = Guid.NewGuid();
        PlayBackService Service => new(Database, new PlayBackContextResolver(Database));
        CancellationToken Token => TestContext.Current.CancellationToken;

        PlayBackCommand Command(PlayBackOperation operation, long version = 0) =>
            new(Guid.NewGuid(), version, deviceId, operation);

        static Guid CurrentEntry(PlayBackState state) =>
            state.CurrentEntryId ?? throw new InvalidOperationException("Expected an active queue entry.");

        async Task<(Track First, Track Second)> SeedTracksAsync()
        {
            var owner = TestEntities.User();
            var first = TestEntities.Track(owner, "First");
            var second = TestEntities.Track(owner, "Second");
            await SeedAsync(owner, first, second);
            return (first, second);
        }

        [Fact]
        public async Task Restore_LegacyQueueRepeat_NormalizesToOff()
        {
            var (first, _) = await SeedTracksAsync();
            var started = await Service.ExecuteAsync(
                1,
                Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart())),
                Token);

            Assert.False(started.IsError);

            var session = await Database.PlayBackSessions.SingleAsync(Token);
            session.State = session.State.Replace("\"repeat\":\"Off\"", "\"repeat\":\"Queue\"");
            await Database.SaveChangesAsync(Token);

            var restored = await Service.GetAsync(1, Token);

            Assert.Equal(RepeatMode.Off, restored.State.Repeat);
            Assert.Equal(started.Value.State.CurrentEntryId, restored.State.CurrentEntryId);
        }

        [Fact]
        public async Task Start_PlaylistSnapshot_PreservesOccurrencesAndSurvivesPlaylistEdits()
        {
            var (first, second) = await SeedTracksAsync();
            var playlist = TestEntities.PlayList(1);
            playlist.User = await Database.Users.SingleAsync(Token);
            var firstEntry = new PlayListHasTrack { PlayListId = playlist.Id, TrackId = first.Id, Position = 0 };
            var duplicate = new PlayListHasTrack { PlayListId = playlist.Id, TrackId = first.Id, Position = 1 };
            await SeedAsync(playlist, firstEntry, duplicate,
                new PlayListHasTrack { PlayListId = playlist.Id, TrackId = second.Id, Position = 2 });

            var started = await Service.ExecuteAsync(1, Command(new StartPlayBackOperation(new PlaylistPlayBackContext(playlist.Id), new SourceItemPlayBackStart(duplicate.Id))), Token);
            Assert.False(started.IsError);
            Assert.Equal(3, started.Value.State.Items.Count);
            Assert.Equal(duplicate.Id, started.Value.State.Items.Single(i => i.Id == started.Value.State.CurrentEntryId).SourceItemId);
            Database.PlayListHasTracks.Remove(duplicate);
            await Database.SaveChangesAsync(Token);
            var restored = await Service.GetAsync(1, Token);
            Assert.Equal(3, restored.State.Items.Count);
        }

        [Fact]
        public async Task Retry_CommittedStart_IsDeduplicated_AndPayloadReuseIsRejected()
        {
            var (first, _) = await SeedTracksAsync();
            var command = Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart()));
            var firstResult = await Service.ExecuteAsync(1, command, Token);
            var retried = await Service.ExecuteAsync(1, command, Token);
            Assert.False(retried.IsError);
            Assert.Equal(firstResult.Value.Version, retried.Value.Version);
            Assert.Equal(firstResult.Value.State.CurrentEntryId, retried.Value.State.CurrentEntryId);
            var reused = await Service.ExecuteAsync(1, command with { Operation = new ClearPlayBackOperation() }, Token);
            Assert.Equal(ErrorType.Conflict, reused.FirstError.Type);
            Assert.Equal(1, await Database.PlayBackCommandReceipts.CountAsync(Token));
        }

        [Fact]
        public async Task StaleVersion_AndDelayedEnded_DoNotAdvanceQueue()
        {
            var (first, second) = await SeedTracksAsync();
            var started = (await Service.ExecuteAsync(1, Command(new StartPlayBackOperation(new SelectionPlayBackContext([first.Id, second.Id]), new BeginningPlayBackStart())), Token)).Value;
            var advanced = await Service.ExecuteAsync(1, Command(new NextPlayBackOperation(CurrentEntry(started.State)), started.Version), Token);
            Assert.False(advanced.IsError);
            var stale = await Service.ExecuteAsync(1, Command(new NextPlayBackOperation(CurrentEntry(started.State)), started.Version), Token);
            Assert.Equal(ErrorType.Conflict, stale.FirstError.Type);
            var delayed = await Service.ExecuteAsync(1, Command(new EndedPlayBackOperation(CurrentEntry(started.State)), advanced.Value.Version), Token);
            Assert.Equal(ErrorType.Conflict, delayed.FirstError.Type);
            Assert.Equal(advanced.Value.State.CurrentEntryId, (await Service.GetAsync(1, Token)).State.CurrentEntryId);
        }

        [Fact]
        public async Task TakeOver_RevokesPreviousDevice_AndRestoresPaused()
        {
            var (first, _) = await SeedTracksAsync();
            var started = (await Service.ExecuteAsync(1, Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart())), Token)).Value;
            var otherDevice = Guid.NewGuid();
            var takeover = await Service.ExecuteAsync(1, Command(new TakeOverPlayBackOperation(), started.Version) with { DeviceId = otherDevice }, Token);
            Assert.False(takeover.IsError);
            Assert.False(takeover.Value.State.IsPlaying);
            var checkpoint = await Service.ExecuteAsync(1, Command(new CheckpointPlayBackOperation(CurrentEntry(started.State), 0, IsPlaying: true), takeover.Value.Version), Token);
            Assert.Equal(ErrorType.Conflict, checkpoint.FirstError.Type);
        }

        [Fact]
        public async Task PrivatePlaylist_AndUnavailableSelection_AreRejected()
        {
            var (first, _) = await SeedTracksAsync();
            var playlist = TestEntities.PlayList(1);
            await SeedAsync(playlist);
            var denied = await Service.ExecuteAsync(2, Command(new StartPlayBackOperation(new PlaylistPlayBackContext(playlist.Id), new BeginningPlayBackStart())), Token);
            Assert.Equal(ErrorType.NotFound, denied.FirstError.Type);
            first.Audio.TranscodeStatus = ProcessingStatus.Pending;
            await Database.SaveChangesAsync(Token);
            var unavailable = await Service.ExecuteAsync(1, Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart())), Token);
            Assert.Equal(ErrorType.Validation, unavailable.FirstError.Type);
        }

        [Fact]
        public async Task Next_SkipsTracksThatBecameUnavailable()
        {
            var (first, second) = await SeedTracksAsync();
            var owner = await Database.Users.SingleAsync(Token);
            var third = TestEntities.Track(owner, "Third");
            await SeedAsync(third);
            var started = (await Service.ExecuteAsync(1, Command(new StartPlayBackOperation(new SelectionPlayBackContext([first.Id, second.Id, third.Id]), new BeginningPlayBackStart())), Token)).Value;
            second.LifeCycleStatus = LifeCycleStatus.Removing;
            await Database.SaveChangesAsync(Token);
            var advanced = await Service.ExecuteAsync(1, Command(new NextPlayBackOperation(CurrentEntry(started.State)), started.Version), Token);
            Assert.False(advanced.IsError);
            Assert.Equal(third.Id, advanced.Value.State.Items.Single(i => i.Id == advanced.Value.State.CurrentEntryId).TrackId);
            Assert.DoesNotContain(advanced.Value.State.Items, i => i.TrackId == second.Id);
        }

        [Fact]
        public void InsertNext_StaysAheadOfShuffle_AndClearPreservesCurrent()
        {
            var items = Enumerable.Range(0, 4).Select(i => new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, i, PlayBackContextType.Selection)).ToList();
            var state = new PlayBackState { Items = [.. items], CurrentEntryId = items[0].Id, ActiveDeviceId = deviceId };
            var priority = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackContextType.Track);
            Assert.False(PlayBackQueue.Apply(state, Command(new InsertPlayBackOperation(new TrackPlayBackContext(priority.TrackId), QueuePlacement.Next)), [priority], DateTime.UtcNow).IsError);
            PlayBackQueue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true) ])), [], DateTime.UtcNow);
            Assert.Equal(priority.Id, state.Items[1].Id);
            var removal = PlayBackQueue.Apply(state, Command(new RemovePlayBackOperation(CurrentEntry(state))), [], DateTime.UtcNow);
            Assert.True(removal.IsError);
            PlayBackQueue.Apply(state, Command(new ClearPlayBackOperation()), [], DateTime.UtcNow);
            Assert.Single(state.Items);
            Assert.Equal(items[0].Id, state.CurrentEntryId);
        }

        [Fact]
        public void Shuffle_RestoresOriginalUpcomingOrder_AndManualNextIgnoresRepeatTrack()
        {
            var items = Enumerable.Range(0, 8).Select(i => new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, i, PlayBackContextType.Selection)).ToList();
            var state = new PlayBackState { Items = [.. items], CurrentEntryId = items[0].Id, ActiveDeviceId = deviceId, Repeat = RepeatMode.Track };
            Assert.False(PlayBackQueue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true) ])), [], DateTime.UtcNow).IsError);
            Assert.Equal(items[0].Id, state.CurrentEntryId);
            Assert.False(PlayBackQueue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: false) ])), [], DateTime.UtcNow).IsError);
            Assert.Equal(items, state.Items);
            PlayBackQueue.Apply(state, Command(new EndedPlayBackOperation(items[0].Id)), [], DateTime.UtcNow);
            Assert.Equal(items[0].Id, state.CurrentEntryId);
            PlayBackQueue.Apply(state, Command(new NextPlayBackOperation(items[0].Id)), [], DateTime.UtcNow);
            Assert.Equal(items[1].Id, state.CurrentEntryId);
        }
    }
}
