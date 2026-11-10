using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Services;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Xunit;
using NSubstitute;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackServiceTests : HandlerTestBase
    {
        readonly PlayBackQueue queue = new(TestConfigurations.PlayBack());
        readonly IEventBus eventBus = Substitute.For<IEventBus>();

        readonly Guid deviceId = Guid.NewGuid();
        PlayBackStateStore StateStore => new(Database);
        PlayBackSnapshotReader SnapshotReader => new(Database, StateStore);

        PlayBackService Service => new(
            Database,
            new PlayBackContextResolver(Database, TestConfigurations.PlayBack()),
            queue,
            eventBus,
            StateStore,
            SnapshotReader);
        CancellationToken Token => TestContext.Current.CancellationToken;

        PlayBackCommand Command(PlayBackOperation operation, long version = 0) =>
            new(Guid.NewGuid(), version, deviceId, operation);

        static Guid CurrentEntry(PlayBackState state) =>
            state.CurrentEntryId ?? throw new InvalidOperationException("Expected an active queue entry.");

        [Fact]
        public async Task RemotePauseResumeAndSeek_PreserveThePlayingDevice_AndPublishChanges()
        {
            var (track, _) = await SeedTracksAsync();
            var started = (await Service.ExecuteAsync(1,
                Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart())), Token)).Value;
            var remoteDevice = Guid.NewGuid();
            var entryId = CurrentEntry(started.State);
            var paused = await Service.ExecuteAsync(1,
                Command(new SetPlayingPlayBackOperation(entryId, IsPlaying: false), started.Version) with { DeviceId = remoteDevice }, Token);

            Assert.False(paused.IsError);
            Assert.False(paused.Value.State.IsPlaying);
            Assert.Equal(deviceId, paused.Value.State.ActiveDeviceId);
            Assert.True(paused.Value.State.PositionRevision > started.State.PositionRevision);
            await eventBus.Received(1).PublishAsync(new PlayBackTrackChangedEvent(1, paused.Value.Version), Token);

            var sought = await Service.ExecuteAsync(1,
                Command(new SeekPlayBackOperation(entryId, 30), paused.Value.Version) with { DeviceId = remoteDevice }, Token);
            Assert.False(sought.IsError);
            Assert.Equal(30, sought.Value.State.PositionSeconds);
            Assert.True(sought.Value.State.PositionRevision > paused.Value.State.PositionRevision);

            var resumed = await Service.ExecuteAsync(1,
                Command(new SetPlayingPlayBackOperation(entryId, IsPlaying: true), sought.Value.Version) with { DeviceId = remoteDevice }, Token);
            Assert.False(resumed.IsError);
            Assert.True(resumed.Value.State.IsPlaying);
            Assert.Equal(deviceId, resumed.Value.State.ActiveDeviceId);
            Assert.Equal(resumed.Value.State.PositionRevision, (await SnapshotReader.GetAsync(1, Token)).State.PositionRevision);

            var stale = await Service.CheckpointAsync(1,
                Command(new CheckpointPlayBackOperation(entryId, 31, IsPlaying: true), started.Version), Token);
            Assert.Equal(ErrorType.Conflict, stale.FirstError.Type);
        }

        [Fact]
        public async Task RemoteControls_UpdateSettingsAndQueue_ButCannotReportProgressOrCompletion()
        {
            var (first, second) = await SeedTracksAsync();
            var started = (await Service.ExecuteAsync(1,
                Command(new StartPlayBackOperation(new SelectionPlayBackContext([first.Id, second.Id]), new BeginningPlayBackStart())), Token)).Value;
            var remoteDevice = Guid.NewGuid();
            var entryId = CurrentEntry(started.State);
            var checkpoint = await Service.CheckpointAsync(1,
                Command(new CheckpointPlayBackOperation(entryId, 10, IsPlaying: true), started.Version) with { DeviceId = remoteDevice }, Token);
            Assert.Equal(ErrorType.Conflict, checkpoint.FirstError.Type);
            var ended = await Service.ExecuteAsync(1,
                Command(new EndedPlayBackOperation(entryId), started.Version) with { DeviceId = remoteDevice }, Token);
            Assert.Equal(ErrorType.Conflict, ended.FirstError.Type);

            var settings = await Service.ExecuteAsync(1,
                Command(new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Track)]), started.Version) with { DeviceId = remoteDevice }, Token);
            Assert.False(settings.IsError);
            Assert.Equal(PlayBackRepeatMode.Track, settings.Value.State.Repeat);
            Assert.Equal(started.State.PositionRevision, settings.Value.State.PositionRevision);

            var next = await Service.ExecuteAsync(1,
                Command(new NextPlayBackOperation(entryId), settings.Value.Version) with { DeviceId = remoteDevice }, Token);
            Assert.False(next.IsError);
            Assert.NotEqual(entryId, next.Value.State.CurrentEntryId);
            Assert.Equal(deviceId, next.Value.State.ActiveDeviceId);
            Assert.True(next.Value.State.PositionRevision > settings.Value.State.PositionRevision);
        }

        [Fact]
        public async Task RepeatAndSeek_AdvancePositionRevision_WhileOrdinaryCheckpointsDoNot()
        {
            var (track, _) = await SeedTracksAsync();
            var started = (await Service.ExecuteAsync(1,
                Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart())), Token)).Value;
            var entryId = CurrentEntry(started.State);
            var checkpoint = await Service.ExecuteAsync(1,
                Command(new CheckpointPlayBackOperation(entryId, 10, IsPlaying: true), started.Version), Token);
            Assert.False(checkpoint.IsError);
            Assert.Equal(started.State.PositionRevision, checkpoint.Value.State.PositionRevision);
            var settings = (await Service.ExecuteAsync(1,
                Command(new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Track)]), checkpoint.Value.Version), Token)).Value;
            var ended = (await Service.ExecuteAsync(1,
                Command(new EndedPlayBackOperation(entryId), settings.Version), Token)).Value;
            Assert.Equal(entryId, ended.State.CurrentEntryId);
            Assert.Equal(0, ended.State.PositionSeconds);
            Assert.True(ended.State.PositionRevision > settings.State.PositionRevision);
        }

        [Fact]
        public async Task Start_AllowsAnAvailableTrackWithZeroDuration()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, "Untimed track", durationSeconds: 0);
            await SeedAsync(owner, track);

            var command = Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart()));
            var result = await Service.ExecuteAsync(1, command, Token);

            Assert.False(result.IsError);
            Assert.True(result.Value.State.IsPlaying);
            Assert.Equal(0, result.Value.State.PositionSeconds);
        }

        [Fact]
        public async Task Checkpoint_RejectsPlayingATrackThatBecameUnavailable()
        {
            var (track, _) = await SeedTracksAsync();
            var start = Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart()));
            var started = await Service.ExecuteAsync(1, start, Token);
            Assert.False(started.IsError);

            track.Audio.TranscodeStatus = ProcessingStatus.Pending;
            await Database.SaveChangesAsync(Token);

            var checkpoint = Command(
                new CheckpointPlayBackOperation(CurrentEntry(started.Value.State), 1, IsPlaying: true),
                started.Value.Version);
            var result = await Service.CheckpointAsync(1, checkpoint, Token);

            Assert.True(result.IsError);
            Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
        }

        [Fact]
        public async Task Checkpoint_PersistsProgressOnceAcrossRetries()
        {
            var (track, _) = await SeedTracksAsync();
            var service = Service;
            var start = Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart()));
            var started = await service.ExecuteAsync(1, start, Token);
            Assert.False(started.IsError);

            var checkpoint = Command(
                new CheckpointPlayBackOperation(CurrentEntry(started.Value.State), 1, IsPlaying: true),
                started.Value.Version);

            Assert.False((await service.CheckpointAsync(1, checkpoint, Token)).IsError);
            Assert.False((await service.CheckpointAsync(1, checkpoint, Token)).IsError);

            var snapshot = await SnapshotReader.GetAsync(1, Token);
            Assert.Equal(started.Value.Version + 1, snapshot.Version);
            Assert.Equal(1, snapshot.State.PositionSeconds);
            Assert.Equal(CurrentEntry(started.Value.State), CurrentEntry(snapshot.State));
            await eventBus.Received(1).PublishAsync(Arg.Any<PlayBackTrackChangedEvent>(), Token);
        }

        [Fact]
        public async Task ResolveSelection_RejectsMoreThanTheConfiguredLimit()
        {
            var resolver = new PlayBackContextResolver(Database, TestConfigurations.PlayBack(maximumItems: 1));
            var context = new SelectionPlayBackContext([Guid.NewGuid(), Guid.NewGuid()]);

            var result = await resolver.ResolveAsync(1, context, Token);

            Assert.True(result.IsError);
            Assert.Equal("A bounded track selection is required.", result.FirstError.Description);
        }

        [Fact]
        public void Insert_IntoAnEmptyQueueDoesNotChangeOtherEmptyQueues()
        {
            var state = new PlayBackState { ActiveDeviceId = deviceId };
            var otherState = new PlayBackState();
            var incoming = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            var command = Command(new InsertPlayBackOperation(new TrackPlayBackContext(incoming.TrackId), QueuePlacement.End));

            var result = queue.Apply(state, command, [incoming], DateTime.UtcNow);

            Assert.False(result.IsError);
            Assert.Equal(incoming.Id, Assert.Single(state.Items).Id);
            Assert.Empty(otherState.Items);
        }

        [Fact]
        public void Insert_RejectsExceedingTheConfiguredLimit()
        {
            var limitedQueue = new PlayBackQueue(TestConfigurations.PlayBack(maximumItems: 1));
            var existing = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            var state = new PlayBackState { ActiveDeviceId = deviceId, Items = [existing] };
            var incoming = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            var command = Command(new InsertPlayBackOperation(new TrackPlayBackContext(incoming.TrackId), QueuePlacement.End));

            var result = limitedQueue.Apply(state, command, [incoming], DateTime.UtcNow);

            Assert.True(result.IsError);
            Assert.Equal("Queue limit exceeded.", result.FirstError.Description);
            Assert.Equal(existing, Assert.Single(state.Items));
        }

        async Task<(Track First, Track Second)> SeedTracksAsync()
        {
            var owner = TestEntities.User();
            var first = TestEntities.Track(owner, "First");
            var second = TestEntities.Track(owner, "Second");
            await SeedAsync(owner, first, second);
            return (first, second);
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
            var restored = await SnapshotReader.GetAsync(1, Token);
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
            var changedCommands = new[]
            {
                command with { Operation = new ClearPlayBackOperation() },
                command with { ExpectedVersion = firstResult.Value.Version },
                command with { DeviceId = Guid.NewGuid() },
                command with { Operation = new StartPlayBackOperation(
                    new TrackPlayBackContext(first.Id), new BeginningPlayBackStart(), Shuffle: true) }
            };
            foreach (var changed in changedCommands)
            {
                var reused = await Service.ExecuteAsync(1, changed, Token);
                Assert.Equal(ErrorType.Conflict, reused.FirstError.Type);
            }
            Assert.Equal(1, await Database.PlayBackCommandReceipts.CountAsync(Token));
            var receipt = await Database.PlayBackCommandReceipts.SingleAsync(Token);
            Assert.Equal(PlayBackCommandFingerPrint.Create(command), receipt.FingerPrint);
            Assert.StartsWith("v1:", receipt.FingerPrint);
            await eventBus.Received(1).PublishAsync(new PlayBackTrackChangedEvent(1, firstResult.Value.Version), Token);
        }

        [Fact]
        public async Task UnrecognizedStoredFingerprint_DoesNotExecuteTheCommandAgain()
        {
            var (first, _) = await SeedTracksAsync();
            var command = Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart()));
            await SeedAsync(new PlayBackCommandReceipt
            {
                Id = $"1:{command.CommandId}",
                FingerPrint = "v9:" + new string('A', 64)
            });

            var result = await Service.ExecuteAsync(1, command, Token);

            Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
            Assert.Empty(await Database.PlayBackSessions.ToListAsync(Token));
            Assert.Empty(await Database.PlayBackQueueEntries.ToListAsync(Token));
            await eventBus.DidNotReceive().PublishAsync(Arg.Any<PlayBackTrackChangedEvent>(), Token);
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
            Assert.Equal(advanced.Value.State.CurrentEntryId, (await SnapshotReader.GetAsync(1, Token)).State.CurrentEntryId);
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
            await eventBus.Received(1).PublishAsync(new PlayBackTrackChangedEvent(1, takeover.Value.Version), Token);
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
            var items = Enumerable.Range(0, 4).Select(i => new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, i, PlayBackEntryOrigin.Selection)).ToList();
            var state = new PlayBackState { Items = [.. items], CurrentEntryId = items[0].Id, ActiveDeviceId = deviceId };
            var priority = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            Assert.False(queue.Apply(state, Command(new InsertPlayBackOperation(new TrackPlayBackContext(priority.TrackId), QueuePlacement.Next)), [priority], DateTime.UtcNow).IsError);
            queue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true)])), [], DateTime.UtcNow);
            Assert.Equal(priority.Id, state.Items[1].Id);
            var removal = queue.Apply(state, Command(new RemovePlayBackOperation(CurrentEntry(state))), [], DateTime.UtcNow);
            Assert.True(removal.IsError);
            queue.Apply(state, Command(new ClearPlayBackOperation()), [], DateTime.UtcNow);
            Assert.Single(state.Items);
            Assert.Equal(items[0].Id, state.CurrentEntryId);
        }

        [Fact]
        public void Shuffle_RestoresOriginalUpcomingOrder_AndManualNextIgnoresRepeatTrack()
        {
            var items = Enumerable.Range(0, 8).Select(i => new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, i, PlayBackEntryOrigin.Selection)).ToList();
            var state = new PlayBackState { Items = [.. items], CurrentEntryId = items[0].Id, ActiveDeviceId = deviceId, Repeat = PlayBackRepeatMode.Track };
            Assert.False(queue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true)])), [], DateTime.UtcNow).IsError);
            Assert.Equal(items[0].Id, state.CurrentEntryId);
            Assert.False(queue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: false)])), [], DateTime.UtcNow).IsError);
            Assert.Equal(items, state.Items);
            queue.Apply(state, Command(new EndedPlayBackOperation(items[0].Id)), [], DateTime.UtcNow);
            Assert.Equal(items[0].Id, state.CurrentEntryId);
            queue.Apply(state, Command(new NextPlayBackOperation(items[0].Id)), [], DateTime.UtcNow);
            Assert.Equal(items[1].Id, state.CurrentEntryId);
        }
    }
}
