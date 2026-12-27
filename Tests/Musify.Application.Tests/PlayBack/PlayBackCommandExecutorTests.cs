using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayBack;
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
    public sealed class PlayBackCommandExecutorTests : HandlerTestBase
    {
        readonly PlayBackQueue _queue = new PlayBackQueue(TestConfigurations.PlayBack());

        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly Guid _deviceId = Guid.NewGuid();

        PlayBackStateStore StateStore => new PlayBackStateStore(Database);

        PlayBackSnapshotReader SnapshotReader => PlayBackTestServices.CreateSnapshotReader(Database);

        PlayBackDeviceStore DeviceStore => new PlayBackDeviceStore(Database, TestConfigurations.PlayBack(), TestClock.Create());

        PlayBackCommandExecutor CommandExecutor => PlayBackTestServices.CreateExecutor(
            Database,
            _eventBus,
            TestConfigurations.PlayBack(autoplayLowWaterMark: 0));

        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task<ExecutePlayBackResult> ExecuteAndReadAsync(
            long userId,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            var handler = new ExecutePlayBackCommandHandler(CommandExecutor, SnapshotReader);
            return await handler.Handle(
                new ExecutePlayBackCommand(userId, command),
                cancellationToken);
        }

        async Task<SavePlayBackCheckpointResult> SaveCheckpointAsync(
            long userId,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            var operation = (CheckpointPlayBackOperation)command.Operation;
            var handler = new SavePlayBackCheckpointCommandHandler(CommandExecutor);
            return await handler.Handle(
                new SavePlayBackCheckpointCommand(userId, command.Metadata, operation),
                cancellationToken);
        }

        PlayBackCommand Command(PlayBackOperation operation, long version = 0) =>
            new(Guid.NewGuid(), version, _deviceId, operation);

        static PlayBackCommand WithDevice(PlayBackCommand command, Guid deviceId) =>
            command with { Metadata = command.Metadata with { DeviceId = deviceId } };

        static Guid CurrentEntry(PlayBackState state) =>
            state.CurrentEntryId ?? throw new InvalidOperationException("Expected an active queue entry.");

        [Fact]
        public async Task RemotePauseResumeAndSeek_PreserveThePlayingDevice_AndPublishChanges()
        {
            var (track, _) = await SeedTracksAsync();
            var started = (await ExecuteAndReadAsync(1,
                Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart(), Shuffle: false)), Token)).AssertSuccess<PlayBackSnapshot>();
            var remoteDevice = Guid.NewGuid();
            var entryId = CurrentEntry(started.State);
            var paused = await ExecuteAndReadAsync(1,
                WithDevice(Command(new SetPlayingPlayBackOperation(entryId, IsPlaying: false), started.Version), remoteDevice), Token);

            paused.AssertSuccess();
            Assert.False(paused.AssertSuccess<PlayBackSnapshot>().State.IsPlaying);
            Assert.Equal(_deviceId, paused.AssertSuccess<PlayBackSnapshot>().State.ActiveDeviceId);
            Assert.True(paused.AssertSuccess<PlayBackSnapshot>().State.PositionRevision > started.State.PositionRevision);
            await _eventBus.Received(1).PublishAsync(new PlayBackTrackChangedEvent(1, paused.AssertSuccess<PlayBackSnapshot>().Version), Token);

            var sought = await ExecuteAndReadAsync(1,
                WithDevice(Command(new SeekPlayBackOperation(entryId, 30), paused.AssertSuccess<PlayBackSnapshot>().Version), remoteDevice), Token);
            sought.AssertSuccess();
            Assert.Equal(30, sought.AssertSuccess<PlayBackSnapshot>().State.PositionSeconds);
            Assert.True(sought.AssertSuccess<PlayBackSnapshot>().State.PositionRevision > paused.AssertSuccess<PlayBackSnapshot>().State.PositionRevision);

            var resumed = await ExecuteAndReadAsync(1,
                WithDevice(Command(new SetPlayingPlayBackOperation(entryId, IsPlaying: true), sought.AssertSuccess<PlayBackSnapshot>().Version), remoteDevice), Token);
            resumed.AssertSuccess();
            Assert.True(resumed.AssertSuccess<PlayBackSnapshot>().State.IsPlaying);
            Assert.Equal(_deviceId, resumed.AssertSuccess<PlayBackSnapshot>().State.ActiveDeviceId);
            Assert.Equal(resumed.AssertSuccess<PlayBackSnapshot>().State.PositionRevision, (await SnapshotReader.GetAsync(1, Token)).State.PositionRevision);

            var stale = await SaveCheckpointAsync(1,
                Command(new CheckpointPlayBackOperation(entryId, 31, IsPlaying: true), started.Version), Token);
            Assert.IsAssignableFrom<Conflict>(stale.Value);
        }

        [Fact]
        public async Task RemoteControls_UpdateSettingsAndQueue_ButCannotReportProgressOrCompletion()
        {
            var (first, second) = await SeedTracksAsync();
            var started = (await ExecuteAndReadAsync(1,
                Command(new StartPlayBackOperation(new SelectionPlayBackContext([first.Id, second.Id]), new BeginningPlayBackStart(), Shuffle: false)), Token)).AssertSuccess<PlayBackSnapshot>();
            var remoteDevice = Guid.NewGuid();
            var entryId = CurrentEntry(started.State);
            var checkpoint = await SaveCheckpointAsync(1,
                WithDevice(Command(new CheckpointPlayBackOperation(entryId, 10, IsPlaying: true), started.Version), remoteDevice), Token);
            Assert.IsAssignableFrom<Conflict>(checkpoint.Value);
            var ended = await ExecuteAndReadAsync(1,
                WithDevice(Command(new EndedPlayBackOperation(entryId), started.Version), remoteDevice), Token);
            Assert.IsAssignableFrom<Conflict>(ended.Value);

            var settings = await ExecuteAndReadAsync(1,
                WithDevice(Command(new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Track)]), started.Version), remoteDevice), Token);
            settings.AssertSuccess();
            Assert.Equal(PlayBackRepeatMode.Track, settings.AssertSuccess<PlayBackSnapshot>().State.Repeat);
            Assert.Equal(started.State.PositionRevision, settings.AssertSuccess<PlayBackSnapshot>().State.PositionRevision);

            var next = await ExecuteAndReadAsync(1,
                WithDevice(Command(new NextPlayBackOperation(entryId), settings.AssertSuccess<PlayBackSnapshot>().Version), remoteDevice), Token);
            next.AssertSuccess();
            Assert.NotEqual(entryId, next.AssertSuccess<PlayBackSnapshot>().State.CurrentEntryId);
            Assert.Equal(_deviceId, next.AssertSuccess<PlayBackSnapshot>().State.ActiveDeviceId);
            Assert.True(next.AssertSuccess<PlayBackSnapshot>().State.PositionRevision > settings.AssertSuccess<PlayBackSnapshot>().State.PositionRevision);
        }

        [Fact]
        public async Task RepeatAndSeek_AdvancePositionRevision_WhileOrdinaryCheckpointsDoNot()
        {
            var (track, _) = await SeedTracksAsync();
            var started = (await ExecuteAndReadAsync(1,
                Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart(), Shuffle: false)), Token)).AssertSuccess<PlayBackSnapshot>();
            var entryId = CurrentEntry(started.State);
            var checkpoint = await ExecuteAndReadAsync(1,
                Command(new CheckpointPlayBackOperation(entryId, 10, IsPlaying: true), started.Version), Token);
            checkpoint.AssertSuccess();
            Assert.Equal(started.State.PositionRevision, checkpoint.AssertSuccess<PlayBackSnapshot>().State.PositionRevision);
            var settings = (await ExecuteAndReadAsync(1,
                Command(new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Track)]), checkpoint.AssertSuccess<PlayBackSnapshot>().Version), Token)).AssertSuccess<PlayBackSnapshot>();
            var ended = (await ExecuteAndReadAsync(1,
                Command(new EndedPlayBackOperation(entryId), settings.Version), Token)).AssertSuccess<PlayBackSnapshot>();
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

            var command = Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart(), Shuffle: false));
            var result = await ExecuteAndReadAsync(1, command, Token);

            result.AssertSuccess();
            Assert.True(result.AssertSuccess<PlayBackSnapshot>().State.IsPlaying);
            Assert.Equal(0, result.AssertSuccess<PlayBackSnapshot>().State.PositionSeconds);
        }

        [Fact]
        public async Task Checkpoint_RejectsPlayingATrackThatBecameUnavailable()
        {
            var (track, _) = await SeedTracksAsync();
            var start = Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart(), Shuffle: false));
            var started = await ExecuteAndReadAsync(1, start, Token);
            started.AssertSuccess();

            track.Audio.TranscodeStatus = ProcessingStatus.Pending;
            await Database.SaveChangesAsync(Token);

            var checkpoint = Command(
                new CheckpointPlayBackOperation(CurrentEntry(started.AssertSuccess<PlayBackSnapshot>().State), 1, IsPlaying: true),
                started.AssertSuccess<PlayBackSnapshot>().Version);
            var result = await SaveCheckpointAsync(1, checkpoint, Token);

            result.AssertError<IAppError>();
            Assert.IsAssignableFrom<Conflict>(result.Value);
        }

        [Fact]
        public async Task Checkpoint_PersistsProgressOnceAcrossRetries()
        {
            var (track, _) = await SeedTracksAsync();
            var start = Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart(), Shuffle: false));
            var started = await ExecuteAndReadAsync(1, start, Token);
            started.AssertSuccess();

            var checkpoint = Command(
                new CheckpointPlayBackOperation(CurrentEntry(started.AssertSuccess<PlayBackSnapshot>().State), 1, IsPlaying: true),
                started.AssertSuccess<PlayBackSnapshot>().Version);

            (await SaveCheckpointAsync(1, checkpoint, Token)).AssertSuccess();
            (await SaveCheckpointAsync(1, checkpoint, Token)).AssertSuccess();

            var snapshot = await SnapshotReader.GetAsync(1, Token);
            Assert.Equal(started.AssertSuccess<PlayBackSnapshot>().Version + 1, snapshot.Version);
            Assert.Equal(1, snapshot.State.PositionSeconds);
            Assert.Equal(CurrentEntry(started.AssertSuccess<PlayBackSnapshot>().State), CurrentEntry(snapshot.State));
            await _eventBus.Received(1).PublishAsync(Arg.Any<PlayBackTrackChangedEvent>(), Token);
        }

        [Fact]
        public async Task ResolveSelection_RejectsMoreThanTheConfiguredLimit()
        {
            var resolver = new PlayBackContextResolver(Database, new PlayListAccess(Database), TestConfigurations.PlayBack(maximumItems: 1));
            var context = new SelectionPlayBackContext([Guid.NewGuid(), Guid.NewGuid()]);

            var result = await resolver.ResolveAsync(1, context, Token);

            result.AssertError<IAppError>();
            Assert.Equal("A bounded track selection is required.", result.AssertError<IAppError>().Description);
        }

        [Fact]
        public void Insert_IntoAnEmptyQueueDoesNotChangeOtherEmptyQueues()
        {
            var state = new PlayBackState { ActiveDeviceId = _deviceId };
            var otherState = new PlayBackState();
            var incoming = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            var command = Command(new InsertPlayBackOperation(new TrackPlayBackContext(incoming.TrackId), QueuePlacement.End));

            var result = _queue.Apply(state, command, [incoming], TestClock.Now, isActiveDeviceOnline: false);

            result.AssertSuccess();
            Assert.Equal(incoming.Id, Assert.Single(state.Items).Id);
            Assert.Empty(otherState.Items);
        }

        [Fact]
        public void Insert_RejectsExceedingTheConfiguredLimit()
        {
            var limitedQueue = new PlayBackQueue(TestConfigurations.PlayBack(maximumItems: 1));
            var existing = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            var state = new PlayBackState { ActiveDeviceId = _deviceId, Items = [existing] };
            var incoming = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            var command = Command(new InsertPlayBackOperation(new TrackPlayBackContext(incoming.TrackId), QueuePlacement.End));

            var result = limitedQueue.Apply(state, command, [incoming], TestClock.Now, isActiveDeviceOnline: false);

            result.AssertError<IAppError>();
            Assert.Equal("Queue limit exceeded.", result.AssertError<IAppError>().Description);
            Assert.Equal(existing, Assert.Single(state.Items));
        }

        sealed record SeededTracks(Track First, Track Second);

        async Task<SeededTracks> SeedTracksAsync()
        {
            var owner = TestEntities.User();
            var first = TestEntities.Track(owner, "First");
            var second = TestEntities.Track(owner, "Second");
            await SeedAsync(owner, first, second);
            return new SeededTracks(first, second);
        }

        [Fact]
        public async Task Start_PlaylistSnapshot_StartsAtTheItemAndSurvivesPlaylistEdits()
        {
            var (first, second) = await SeedTracksAsync();
            var playlist = TestEntities.PlayList(1);
            playlist.User = await Database.Users.SingleAsync(Token);
            var firstEntry = new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playlist.Id, TrackId = first.Id, Position = 0 };
            var secondEntry = new PlayListHasTrack { AddedAt = TestClock.Now, PlayListId = playlist.Id, TrackId = second.Id, Position = 1 };
            await SeedAsync(playlist, firstEntry, secondEntry);

            var started = await ExecuteAndReadAsync(1, Command(new StartPlayBackOperation(new PlayListPlayBackContext(playlist.Id), new SourceItemPlayBackStart(secondEntry.Id), Shuffle: false)), Token);
            started.AssertSuccess();
            Assert.Equal(2, started.AssertSuccess<PlayBackSnapshot>().State.Items.Count);
            Assert.Equal(secondEntry.Id, started.AssertSuccess<PlayBackSnapshot>().State.Items.Single(i => i.Id == started.AssertSuccess<PlayBackSnapshot>().State.CurrentEntryId).SourceItemId);
            Database.PlayListHasTracks.Remove(secondEntry);
            await Database.SaveChangesAsync(Token);
            var restored = await SnapshotReader.GetAsync(1, Token);
            Assert.Equal(2, restored.State.Items.Count);
        }

        [Fact]
        public async Task Retry_CommittedStart_IsDeduplicated_AndPayloadReuseIsRejected()
        {
            var (first, _) = await SeedTracksAsync();
            var command = Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart(), Shuffle: false));
            var firstResult = await ExecuteAndReadAsync(1, command, Token);
            var retried = await ExecuteAndReadAsync(1, command, Token);
            retried.AssertSuccess();
            Assert.Equal(firstResult.AssertSuccess<PlayBackSnapshot>().Version, retried.AssertSuccess<PlayBackSnapshot>().Version);
            Assert.Equal(firstResult.AssertSuccess<PlayBackSnapshot>().State.CurrentEntryId, retried.AssertSuccess<PlayBackSnapshot>().State.CurrentEntryId);
            var changedCommands = new[]
            {
                command with { Operation = new ClearPlayBackOperation() },
                command with
                {
                    Metadata = command.Metadata with { ExpectedVersion = firstResult.AssertSuccess<PlayBackSnapshot>().Version }
                },
                WithDevice(command, Guid.NewGuid()),
                command with { Operation = new StartPlayBackOperation(
                    new TrackPlayBackContext(first.Id), new BeginningPlayBackStart(), Shuffle: true) }
            };
            foreach (var changed in changedCommands)
            {
                var reused = await ExecuteAndReadAsync(1, changed, Token);
                Assert.IsAssignableFrom<Conflict>(reused.Value);
            }

            Assert.Equal(1, await Database.PlayBackCommandReceipts.CountAsync(Token));
            var receipt = await Database.PlayBackCommandReceipts.SingleAsync(Token);
            Assert.Equal(PlayBackCommandFingerprint.Create(command), receipt.FingerPrint);
            Assert.StartsWith("v1:", receipt.FingerPrint);
            await _eventBus.Received(1).PublishAsync(new PlayBackTrackChangedEvent(1, firstResult.AssertSuccess<PlayBackSnapshot>().Version), Token);
        }

        [Fact]
        public async Task UnrecognizedStoredFingerprint_DoesNotExecuteTheCommandAgain()
        {
            var (first, _) = await SeedTracksAsync();
            var command = Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart(), Shuffle: false));
            await SeedAsync(new PlayBackCommandReceipt
            {
                Id = $"1:{command.Metadata.CommandId}",
                FingerPrint = "v9:" + new string('A', 64)
            });

            var result = await ExecuteAndReadAsync(1, command, Token);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.Empty(await Database.PlayBackSessions.ToListAsync(Token));
            Assert.Empty(await Database.PlayBackQueueEntries.ToListAsync(Token));
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<PlayBackTrackChangedEvent>(), Token);
        }

        [Fact]
        public async Task Retry_LegacyMultiSettingReceipt_ConflictsWithoutReapplyingCommand()
        {
            var (track, _) = await SeedTracksAsync();
            var start = await ExecuteAndReadAsync(
                1,
                Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart(), Shuffle: false)),
                Token);
            start.AssertSuccess();

            var commandId = Guid.Parse("33333333-3333-4333-8333-333333333333");
            var legacyDeviceId = Guid.Parse("44444444-4444-4444-8444-444444444444");
            var command = new PlayBackCommand(
                commandId,
                start.AssertSuccess<PlayBackSnapshot>().Version,
                legacyDeviceId,
                new SettingsPlayBackOperation([
                    new RepeatPlayBackSetting(PlayBackRepeatMode.Track),
                    new ShufflePlayBackSetting(Shuffle: true)]));

            await SeedAsync(new PlayBackCommandReceipt
            {
                Id = $"1:{commandId}",
                FingerPrint = "v1:584BCB866DAF0766930E8991AED9701CB6B5AFC3C3ABC9F6C9DE3ED6A8DEC4F7"
            });

            var retry = await ExecuteAndReadAsync(1, command, Token);

            Assert.IsAssignableFrom<Conflict>(retry.Value);
            var snapshot = await SnapshotReader.GetAsync(1, Token);
            Assert.Equal(start.AssertSuccess<PlayBackSnapshot>().Version, snapshot.Version);
            Assert.Equal(PlayBackRepeatMode.Off, snapshot.State.Repeat);
            Assert.False(snapshot.State.Shuffle);
            await _eventBus.Received(1).PublishAsync(
                new PlayBackTrackChangedEvent(1, start.AssertSuccess<PlayBackSnapshot>().Version),
                Token);
        }

        [Fact]
        public async Task StaleVersion_AndDelayedEnded_DoNotAdvanceQueue()
        {
            var (first, second) = await SeedTracksAsync();
            var started = (await ExecuteAndReadAsync(1, Command(new StartPlayBackOperation(new SelectionPlayBackContext([first.Id, second.Id]), new BeginningPlayBackStart(), Shuffle: false)), Token)).AssertSuccess<PlayBackSnapshot>();
            var advanced = await ExecuteAndReadAsync(1, Command(new NextPlayBackOperation(CurrentEntry(started.State)), started.Version), Token);
            advanced.AssertSuccess();
            var stale = await ExecuteAndReadAsync(1, Command(new NextPlayBackOperation(CurrentEntry(started.State)), started.Version), Token);
            Assert.IsAssignableFrom<Conflict>(stale.Value);
            var delayed = await ExecuteAndReadAsync(1, Command(new EndedPlayBackOperation(CurrentEntry(started.State)), advanced.AssertSuccess<PlayBackSnapshot>().Version), Token);
            Assert.IsAssignableFrom<Conflict>(delayed.Value);
            Assert.Equal(advanced.AssertSuccess<PlayBackSnapshot>().State.CurrentEntryId, (await SnapshotReader.GetAsync(1, Token)).State.CurrentEntryId);
        }

        [Fact]
        public async Task TakeOver_RevokesPreviousDevice_AndRestoresPaused()
        {
            var (first, _) = await SeedTracksAsync();
            var started = (await ExecuteAndReadAsync(1, Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart(), Shuffle: false)), Token)).AssertSuccess<PlayBackSnapshot>();
            var otherDevice = Guid.NewGuid();
            var takeover = await ExecuteAndReadAsync(1, WithDevice(Command(new TakeOverPlayBackOperation(), started.Version), otherDevice), Token);
            takeover.AssertSuccess();
            Assert.False(takeover.AssertSuccess<PlayBackSnapshot>().State.IsPlaying);
            await _eventBus.Received(1).PublishAsync(new PlayBackTrackChangedEvent(1, takeover.AssertSuccess<PlayBackSnapshot>().Version), Token);
            var checkpoint = await ExecuteAndReadAsync(1, Command(new CheckpointPlayBackOperation(CurrentEntry(started.State), 0, IsPlaying: true), takeover.AssertSuccess<PlayBackSnapshot>().Version), Token);
            Assert.IsAssignableFrom<Conflict>(checkpoint.Value);
        }

        [Fact]
        public async Task PrivatePlaylist_AndUnavailableSelection_AreRejected()
        {
            var (first, _) = await SeedTracksAsync();
            var playlist = TestEntities.PlayList(1);
            await SeedAsync(playlist);
            var denied = await ExecuteAndReadAsync(2, Command(new StartPlayBackOperation(new PlayListPlayBackContext(playlist.Id), new BeginningPlayBackStart(), Shuffle: false)), Token);
            Assert.IsAssignableFrom<NotFound>(denied.Value);
            first.Audio.TranscodeStatus = ProcessingStatus.Pending;
            await Database.SaveChangesAsync(Token);
            var unavailable = await ExecuteAndReadAsync(1, Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart(), Shuffle: false)), Token);
            Assert.IsAssignableFrom<ValidationFailed>(unavailable.Value);
        }

        [Fact]
        public async Task Next_SkipsTracksThatBecameUnavailable()
        {
            var (first, second) = await SeedTracksAsync();
            var owner = await Database.Users.SingleAsync(Token);
            var third = TestEntities.Track(owner, "Third");
            await SeedAsync(third);
            var started = (await ExecuteAndReadAsync(1, Command(new StartPlayBackOperation(new SelectionPlayBackContext([first.Id, second.Id, third.Id]), new BeginningPlayBackStart(), Shuffle: false)), Token)).AssertSuccess<PlayBackSnapshot>();
            second.LifeCycleStatus = LifeCycleStatus.Removing;
            await Database.SaveChangesAsync(Token);
            var advanced = await ExecuteAndReadAsync(1, Command(new NextPlayBackOperation(CurrentEntry(started.State)), started.Version), Token);
            advanced.AssertSuccess();
            Assert.Equal(third.Id, advanced.AssertSuccess<PlayBackSnapshot>().State.Items.Single(i => i.Id == advanced.AssertSuccess<PlayBackSnapshot>().State.CurrentEntryId).TrackId);
            Assert.DoesNotContain(advanced.AssertSuccess<PlayBackSnapshot>().State.Items, i => i.TrackId == second.Id);
        }

        [Fact]
        public void InsertNext_StaysAheadOfShuffle_AndClearRemovesOnlyManualEntries()
        {
            var items = Enumerable.Range(0, 4).Select(i => new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, i, PlayBackEntryOrigin.Selection)).ToList();
            var state = new PlayBackState { Items = [.. items], CurrentEntryId = items[0].Id, ActiveDeviceId = _deviceId };
            var priority = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            _queue.Apply(state, Command(new InsertPlayBackOperation(new TrackPlayBackContext(priority.TrackId), QueuePlacement.Next)), [priority], TestClock.Now, isActiveDeviceOnline: false).AssertSuccess();
            _queue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true)])), [], TestClock.Now, isActiveDeviceOnline: false);
            Assert.Equal(priority.Id, state.Items[1].Id);
            var removal = _queue.Apply(state, Command(new RemovePlayBackOperation(CurrentEntry(state))), [], TestClock.Now, isActiveDeviceOnline: false);
            removal.AssertError<IAppError>();
            _queue.Apply(state, Command(new ClearPlayBackOperation()), [], TestClock.Now, isActiveDeviceOnline: false);
            Assert.Equal(items.Select(item => item.Id).Order(), state.Items.Select(item => item.Id).Order());
            Assert.Equal(items[0].Id, state.CurrentEntryId);
        }

        [Fact]
        public void Shuffle_RestoresOriginalUpcomingOrder_AndManualNextIgnoresRepeatTrack()
        {
            var items = Enumerable.Range(0, 8).Select(i => new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, i, PlayBackEntryOrigin.Selection)).ToList();
            var state = new PlayBackState { Items = [.. items], CurrentEntryId = items[0].Id, ActiveDeviceId = _deviceId, Repeat = PlayBackRepeatMode.Track };
            _queue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true)])), [], TestClock.Now, isActiveDeviceOnline: false).AssertSuccess();
            Assert.Equal(items[0].Id, state.CurrentEntryId);
            _queue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: false)])), [], TestClock.Now, isActiveDeviceOnline: false).AssertSuccess();
            Assert.Equal(items, state.Items);
            _queue.Apply(state, Command(new EndedPlayBackOperation(items[0].Id)), [], TestClock.Now, isActiveDeviceOnline: false);
            Assert.Equal(items[0].Id, state.CurrentEntryId);
            _queue.Apply(state, Command(new NextPlayBackOperation(items[0].Id)), [], TestClock.Now, isActiveDeviceOnline: false);
            Assert.Equal(items[1].Id, state.CurrentEntryId);
        }
    }
}
