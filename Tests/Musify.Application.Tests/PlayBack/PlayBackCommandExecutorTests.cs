using ErrorOr;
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
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Domain.ValueObjects.PlayBack;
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

        PlayBackSnapShotReader SnapshotReader => new PlayBackSnapShotReader(Database, StateStore);

        PlayBackDeviceStore DeviceStore => new PlayBackDeviceStore(Database, TestConfigurations.PlayBack(), TimeProvider.System);

        PlayBackCommandExecutor CommandExecutor => new PlayBackCommandExecutor(
            Database,
            new PlayBackContextResolver(Database, TestConfigurations.PlayBack()),
            _queue,
            _eventBus,
            StateStore,
            DeviceStore,
            TimeProvider.System);

        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task<ErrorOr<PlayBackSnapShot>> ExecuteAndReadAsync(
            long userId,
            PlayBackCommand command,
            CancellationToken cancellationToken)
        {
            var handler = new ExecutePlayBackCommandHandler(CommandExecutor, SnapshotReader);
            return await handler.Handle(
                new ExecutePlayBackCommand(userId, command),
                cancellationToken);
        }

        async Task<ErrorOr<Success>> SaveCheckpointAsync(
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
                Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart())), Token)).Value;
            var remoteDevice = Guid.NewGuid();
            var entryId = CurrentEntry(started.State);
            var paused = await ExecuteAndReadAsync(1,
                WithDevice(Command(new SetPlayingPlayBackOperation(entryId, IsPlaying: false), started.Version), remoteDevice), Token);

            Assert.False(paused.IsError);
            Assert.False(paused.Value.State.IsPlaying);
            Assert.Equal(_deviceId, paused.Value.State.ActiveDeviceId);
            Assert.True(paused.Value.State.PositionRevision > started.State.PositionRevision);
            await _eventBus.Received(1).PublishAsync(new PlayBackTrackChangedEvent(1, paused.Value.Version), Token);

            var sought = await ExecuteAndReadAsync(1,
                WithDevice(Command(new SeekPlayBackOperation(entryId, 30), paused.Value.Version), remoteDevice), Token);
            Assert.False(sought.IsError);
            Assert.Equal(30, sought.Value.State.PositionSeconds);
            Assert.True(sought.Value.State.PositionRevision > paused.Value.State.PositionRevision);

            var resumed = await ExecuteAndReadAsync(1,
                WithDevice(Command(new SetPlayingPlayBackOperation(entryId, IsPlaying: true), sought.Value.Version), remoteDevice), Token);
            Assert.False(resumed.IsError);
            Assert.True(resumed.Value.State.IsPlaying);
            Assert.Equal(_deviceId, resumed.Value.State.ActiveDeviceId);
            Assert.Equal(resumed.Value.State.PositionRevision, (await SnapshotReader.GetAsync(1, Token)).State.PositionRevision);

            var stale = await SaveCheckpointAsync(1,
                Command(new CheckpointPlayBackOperation(entryId, 31, IsPlaying: true), started.Version), Token);
            Assert.Equal(ErrorType.Conflict, stale.FirstError.Type);
        }

        [Fact]
        public async Task RemoteControls_UpdateSettingsAndQueue_ButCannotReportProgressOrCompletion()
        {
            var (first, second) = await SeedTracksAsync();
            var started = (await ExecuteAndReadAsync(1,
                Command(new StartPlayBackOperation(new SelectionPlayBackContext([first.Id, second.Id]), new BeginningPlayBackStart())), Token)).Value;
            var remoteDevice = Guid.NewGuid();
            var entryId = CurrentEntry(started.State);
            var checkpoint = await SaveCheckpointAsync(1,
                WithDevice(Command(new CheckpointPlayBackOperation(entryId, 10, IsPlaying: true), started.Version), remoteDevice), Token);
            Assert.Equal(ErrorType.Conflict, checkpoint.FirstError.Type);
            var ended = await ExecuteAndReadAsync(1,
                WithDevice(Command(new EndedPlayBackOperation(entryId), started.Version), remoteDevice), Token);
            Assert.Equal(ErrorType.Conflict, ended.FirstError.Type);

            var settings = await ExecuteAndReadAsync(1,
                WithDevice(Command(new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Track)]), started.Version), remoteDevice), Token);
            Assert.False(settings.IsError);
            Assert.Equal(PlayBackRepeatMode.Track, settings.Value.State.Repeat);
            Assert.Equal(started.State.PositionRevision, settings.Value.State.PositionRevision);

            var next = await ExecuteAndReadAsync(1,
                WithDevice(Command(new NextPlayBackOperation(entryId), settings.Value.Version), remoteDevice), Token);
            Assert.False(next.IsError);
            Assert.NotEqual(entryId, next.Value.State.CurrentEntryId);
            Assert.Equal(_deviceId, next.Value.State.ActiveDeviceId);
            Assert.True(next.Value.State.PositionRevision > settings.Value.State.PositionRevision);
        }

        [Fact]
        public async Task RepeatAndSeek_AdvancePositionRevision_WhileOrdinaryCheckpointsDoNot()
        {
            var (track, _) = await SeedTracksAsync();
            var started = (await ExecuteAndReadAsync(1,
                Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart())), Token)).Value;
            var entryId = CurrentEntry(started.State);
            var checkpoint = await ExecuteAndReadAsync(1,
                Command(new CheckpointPlayBackOperation(entryId, 10, IsPlaying: true), started.Version), Token);
            Assert.False(checkpoint.IsError);
            Assert.Equal(started.State.PositionRevision, checkpoint.Value.State.PositionRevision);
            var settings = (await ExecuteAndReadAsync(1,
                Command(new SettingsPlayBackOperation([new RepeatPlayBackSetting(PlayBackRepeatMode.Track)]), checkpoint.Value.Version), Token)).Value;
            var ended = (await ExecuteAndReadAsync(1,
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
            var result = await ExecuteAndReadAsync(1, command, Token);

            Assert.False(result.IsError);
            Assert.True(result.Value.State.IsPlaying);
            Assert.Equal(0, result.Value.State.PositionSeconds);
        }

        [Fact]
        public async Task Checkpoint_RejectsPlayingATrackThatBecameUnavailable()
        {
            var (track, _) = await SeedTracksAsync();
            var start = Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart()));
            var started = await ExecuteAndReadAsync(1, start, Token);
            Assert.False(started.IsError);

            track.Audio.TranscodeStatus = ProcessingStatus.Pending;
            await Database.SaveChangesAsync(Token);

            var checkpoint = Command(
                new CheckpointPlayBackOperation(CurrentEntry(started.Value.State), 1, IsPlaying: true),
                started.Value.Version);
            var result = await SaveCheckpointAsync(1, checkpoint, Token);

            Assert.True(result.IsError);
            Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
        }

        [Fact]
        public async Task Checkpoint_PersistsProgressOnceAcrossRetries()
        {
            var (track, _) = await SeedTracksAsync();
            var start = Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart()));
            var started = await ExecuteAndReadAsync(1, start, Token);
            Assert.False(started.IsError);

            var checkpoint = Command(
                new CheckpointPlayBackOperation(CurrentEntry(started.Value.State), 1, IsPlaying: true),
                started.Value.Version);

            Assert.False((await SaveCheckpointAsync(1, checkpoint, Token)).IsError);
            Assert.False((await SaveCheckpointAsync(1, checkpoint, Token)).IsError);

            var snapshot = await SnapshotReader.GetAsync(1, Token);
            Assert.Equal(started.Value.Version + 1, snapshot.Version);
            Assert.Equal(1, snapshot.State.PositionSeconds);
            Assert.Equal(CurrentEntry(started.Value.State), CurrentEntry(snapshot.State));
            await _eventBus.Received(1).PublishAsync(Arg.Any<PlayBackTrackChangedEvent>(), Token);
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
            var state = new PlayBackState { ActiveDeviceId = _deviceId };
            var otherState = new PlayBackState();
            var incoming = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            var command = Command(new InsertPlayBackOperation(new TrackPlayBackContext(incoming.TrackId), QueuePlacement.End));

            var result = _queue.Apply(state, command, [incoming], DateTime.UtcNow);

            Assert.False(result.IsError);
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

            var result = limitedQueue.Apply(state, command, [incoming], DateTime.UtcNow);

            Assert.True(result.IsError);
            Assert.Equal("Queue limit exceeded.", result.FirstError.Description);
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
        public async Task Start_PlaylistSnapshot_PreservesOccurrencesAndSurvivesPlaylistEdits()
        {
            var (first, second) = await SeedTracksAsync();
            var playlist = TestEntities.PlayList(1);
            playlist.User = await Database.Users.SingleAsync(Token);
            var firstEntry = new PlayListHasTrack { AddedAt = DateTime.UtcNow, PlayListId = playlist.Id, TrackId = first.Id, Position = 0 };
            var duplicate = new PlayListHasTrack { AddedAt = DateTime.UtcNow, PlayListId = playlist.Id, TrackId = first.Id, Position = 1 };
            await SeedAsync(playlist, firstEntry, duplicate,
                new PlayListHasTrack { AddedAt = DateTime.UtcNow, PlayListId = playlist.Id, TrackId = second.Id, Position = 2 });

            var started = await ExecuteAndReadAsync(1, Command(new StartPlayBackOperation(new PlaylistPlayBackContext(playlist.Id), new SourceItemPlayBackStart(duplicate.Id))), Token);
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
            var firstResult = await ExecuteAndReadAsync(1, command, Token);
            var retried = await ExecuteAndReadAsync(1, command, Token);
            Assert.False(retried.IsError);
            Assert.Equal(firstResult.Value.Version, retried.Value.Version);
            Assert.Equal(firstResult.Value.State.CurrentEntryId, retried.Value.State.CurrentEntryId);
            var changedCommands = new[]
            {
                command with { Operation = new ClearPlayBackOperation() },
                command with
                {
                    Metadata = command.Metadata with { ExpectedVersion = firstResult.Value.Version }
                },
                WithDevice(command, Guid.NewGuid()),
                command with { Operation = new StartPlayBackOperation(
                    new TrackPlayBackContext(first.Id), new BeginningPlayBackStart(), Shuffle: true) }
            };
            foreach (var changed in changedCommands)
            {
                var reused = await ExecuteAndReadAsync(1, changed, Token);
                Assert.Equal(ErrorType.Conflict, reused.FirstError.Type);
            }

            Assert.Equal(1, await Database.PlayBackCommandReceipts.CountAsync(Token));
            var receipt = await Database.PlayBackCommandReceipts.SingleAsync(Token);
            Assert.Equal(PlayBackCommandFingerPrint.Create(command), receipt.FingerPrint);
            Assert.StartsWith("v1:", receipt.FingerPrint);
            await _eventBus.Received(1).PublishAsync(new PlayBackTrackChangedEvent(1, firstResult.Value.Version), Token);
        }

        [Fact]
        public async Task UnrecognizedStoredFingerprint_DoesNotExecuteTheCommandAgain()
        {
            var (first, _) = await SeedTracksAsync();
            var command = Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart()));
            await SeedAsync(new PlayBackCommandReceipt
            {
                Id = $"1:{command.Metadata.CommandId}",
                FingerPrint = "v9:" + new string('A', 64)
            });

            var result = await ExecuteAndReadAsync(1, command, Token);

            Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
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
                Command(new StartPlayBackOperation(new TrackPlayBackContext(track.Id), new BeginningPlayBackStart())),
                Token);
            Assert.False(start.IsError);

            var commandId = Guid.Parse("33333333-3333-4333-8333-333333333333");
            var legacyDeviceId = Guid.Parse("44444444-4444-4444-8444-444444444444");
            var command = new PlayBackCommand(
                commandId,
                start.Value.Version,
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

            Assert.Equal(ErrorType.Conflict, retry.FirstError.Type);
            var snapshot = await SnapshotReader.GetAsync(1, Token);
            Assert.Equal(start.Value.Version, snapshot.Version);
            Assert.Equal(PlayBackRepeatMode.Off, snapshot.State.Repeat);
            Assert.False(snapshot.State.Shuffle);
            await _eventBus.Received(1).PublishAsync(
                new PlayBackTrackChangedEvent(1, start.Value.Version),
                Token);
        }

        [Fact]
        public async Task StaleVersion_AndDelayedEnded_DoNotAdvanceQueue()
        {
            var (first, second) = await SeedTracksAsync();
            var started = (await ExecuteAndReadAsync(1, Command(new StartPlayBackOperation(new SelectionPlayBackContext([first.Id, second.Id]), new BeginningPlayBackStart())), Token)).Value;
            var advanced = await ExecuteAndReadAsync(1, Command(new NextPlayBackOperation(CurrentEntry(started.State)), started.Version), Token);
            Assert.False(advanced.IsError);
            var stale = await ExecuteAndReadAsync(1, Command(new NextPlayBackOperation(CurrentEntry(started.State)), started.Version), Token);
            Assert.Equal(ErrorType.Conflict, stale.FirstError.Type);
            var delayed = await ExecuteAndReadAsync(1, Command(new EndedPlayBackOperation(CurrentEntry(started.State)), advanced.Value.Version), Token);
            Assert.Equal(ErrorType.Conflict, delayed.FirstError.Type);
            Assert.Equal(advanced.Value.State.CurrentEntryId, (await SnapshotReader.GetAsync(1, Token)).State.CurrentEntryId);
        }

        [Fact]
        public async Task TakeOver_RevokesPreviousDevice_AndRestoresPaused()
        {
            var (first, _) = await SeedTracksAsync();
            var started = (await ExecuteAndReadAsync(1, Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart())), Token)).Value;
            var otherDevice = Guid.NewGuid();
            var takeover = await ExecuteAndReadAsync(1, WithDevice(Command(new TakeOverPlayBackOperation(), started.Version), otherDevice), Token);
            Assert.False(takeover.IsError);
            Assert.False(takeover.Value.State.IsPlaying);
            await _eventBus.Received(1).PublishAsync(new PlayBackTrackChangedEvent(1, takeover.Value.Version), Token);
            var checkpoint = await ExecuteAndReadAsync(1, Command(new CheckpointPlayBackOperation(CurrentEntry(started.State), 0, IsPlaying: true), takeover.Value.Version), Token);
            Assert.Equal(ErrorType.Conflict, checkpoint.FirstError.Type);
        }

        [Fact]
        public async Task PrivatePlaylist_AndUnavailableSelection_AreRejected()
        {
            var (first, _) = await SeedTracksAsync();
            var playlist = TestEntities.PlayList(1);
            await SeedAsync(playlist);
            var denied = await ExecuteAndReadAsync(2, Command(new StartPlayBackOperation(new PlaylistPlayBackContext(playlist.Id), new BeginningPlayBackStart())), Token);
            Assert.Equal(ErrorType.NotFound, denied.FirstError.Type);
            first.Audio.TranscodeStatus = ProcessingStatus.Pending;
            await Database.SaveChangesAsync(Token);
            var unavailable = await ExecuteAndReadAsync(1, Command(new StartPlayBackOperation(new TrackPlayBackContext(first.Id), new BeginningPlayBackStart())), Token);
            Assert.Equal(ErrorType.Validation, unavailable.FirstError.Type);
        }

        [Fact]
        public async Task Next_SkipsTracksThatBecameUnavailable()
        {
            var (first, second) = await SeedTracksAsync();
            var owner = await Database.Users.SingleAsync(Token);
            var third = TestEntities.Track(owner, "Third");
            await SeedAsync(third);
            var started = (await ExecuteAndReadAsync(1, Command(new StartPlayBackOperation(new SelectionPlayBackContext([first.Id, second.Id, third.Id]), new BeginningPlayBackStart())), Token)).Value;
            second.LifeCycleStatus = LifeCycleStatus.Removing;
            await Database.SaveChangesAsync(Token);
            var advanced = await ExecuteAndReadAsync(1, Command(new NextPlayBackOperation(CurrentEntry(started.State)), started.Version), Token);
            Assert.False(advanced.IsError);
            Assert.Equal(third.Id, advanced.Value.State.Items.Single(i => i.Id == advanced.Value.State.CurrentEntryId).TrackId);
            Assert.DoesNotContain(advanced.Value.State.Items, i => i.TrackId == second.Id);
        }

        [Fact]
        public void InsertNext_StaysAheadOfShuffle_AndClearPreservesCurrent()
        {
            var items = Enumerable.Range(0, 4).Select(i => new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, i, PlayBackEntryOrigin.Selection)).ToList();
            var state = new PlayBackState { Items = [.. items], CurrentEntryId = items[0].Id, ActiveDeviceId = _deviceId };
            var priority = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            Assert.False(_queue.Apply(state, Command(new InsertPlayBackOperation(new TrackPlayBackContext(priority.TrackId), QueuePlacement.Next)), [priority], DateTime.UtcNow).IsError);
            _queue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true)])), [], DateTime.UtcNow);
            Assert.Equal(priority.Id, state.Items[1].Id);
            var removal = _queue.Apply(state, Command(new RemovePlayBackOperation(CurrentEntry(state))), [], DateTime.UtcNow);
            Assert.True(removal.IsError);
            _queue.Apply(state, Command(new ClearPlayBackOperation()), [], DateTime.UtcNow);
            Assert.Single(state.Items);
            Assert.Equal(items[0].Id, state.CurrentEntryId);
        }

        [Fact]
        public void Shuffle_RestoresOriginalUpcomingOrder_AndManualNextIgnoresRepeatTrack()
        {
            var items = Enumerable.Range(0, 8).Select(i => new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, i, PlayBackEntryOrigin.Selection)).ToList();
            var state = new PlayBackState { Items = [.. items], CurrentEntryId = items[0].Id, ActiveDeviceId = _deviceId, Repeat = PlayBackRepeatMode.Track };
            Assert.False(_queue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true)])), [], DateTime.UtcNow).IsError);
            Assert.Equal(items[0].Id, state.CurrentEntryId);
            Assert.False(_queue.Apply(state, Command(new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: false)])), [], DateTime.UtcNow).IsError);
            Assert.Equal(items, state.Items);
            _queue.Apply(state, Command(new EndedPlayBackOperation(items[0].Id)), [], DateTime.UtcNow);
            Assert.Equal(items[0].Id, state.CurrentEntryId);
            _queue.Apply(state, Command(new NextPlayBackOperation(items[0].Id)), [], DateTime.UtcNow);
            Assert.Equal(items[1].Id, state.CurrentEntryId);
        }
    }
}
