using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackTransferTests : HandlerTestBase
    {
        const long UserId = 1;

        readonly PlayBackQueue _queue = new PlayBackQueue(TestConfigurations.PlayBack());

        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly Guid _thisDeviceId = Guid.NewGuid();

        readonly Guid _otherDeviceId = Guid.NewGuid();

        PlayBackStateStore StateStore => new PlayBackStateStore(Database);

        PlayBackSnapShotReader SnapshotReader => new PlayBackSnapShotReader(Database, StateStore);

        PlayBackDeviceStore DeviceStore => new PlayBackDeviceStore(Database, TestConfigurations.PlayBack(), TestClock.Create());

        CancellationToken Token => TestContext.Current.CancellationToken;

        PlayBackCommandExecutor CommandExecutor => new PlayBackCommandExecutor(
            Database,
            new PlayBackContextResolver(Database, new PlayListAccess(Database), TestConfigurations.PlayBack()),
            _queue,
            _eventBus,
            StateStore,
            DeviceStore,
            TestClock.Create());

        async Task<ExecutePlayBackResult> ExecuteAsync(Guid commandDeviceId, PlayBackOperation operation, long version)
        {
            var handler = new ExecutePlayBackCommandHandler(CommandExecutor, SnapshotReader);
            var command = new PlayBackCommand(Guid.NewGuid(), version, commandDeviceId, operation);

            return await handler.Handle(new ExecutePlayBackCommand(UserId, command), Token);
        }

        async Task SeedDeviceAsync(Guid deviceId, int secondsSinceLastSeen = 0)
        {
            var lastSeenAt = TestClock.Now.AddSeconds(-secondsSinceLastSeen);

            await SeedAsync(new PlayBackDevice
            {
                UserId = UserId,
                DeviceId = deviceId,
                Name = "Device",
                Type = PlayBackDeviceType.Web,
                ConnectedAt = lastSeenAt,
                LastSeenAt = lastSeenAt
            });
        }

        async Task<Guid> SeedTrackAsync()
        {
            var owner = await Database.Users.FirstOrDefaultAsync(Token);
            if (owner == null)
            {
                owner = TestEntities.User();
                await SeedAsync(owner);
            }

            var track = TestEntities.Track(owner, "Track");
            await SeedAsync(track);

            return track.Id;
        }

        async Task<PlayBackSnapShot> StartOnAsync(Guid commandDeviceId)
        {
            var trackId = await SeedTrackAsync();
            var started = await ExecuteAsync(
                commandDeviceId,
                new StartPlayBackOperation(new TrackPlayBackContext(trackId), new BeginningPlayBackStart()),
                version: 0);

            started.AssertSuccess();

            return started.AssertSuccess<PlayBackSnapShot>();
        }

        [Fact]
        public async Task Transfer_ToAnOnlineDevice_ChangesOwnerPreservesPlayingAndAdvancesRevision()
        {
            await SeedDeviceAsync(_thisDeviceId);
            await SeedDeviceAsync(_otherDeviceId);
            var started = await StartOnAsync(_thisDeviceId);

            var transferred = await ExecuteAsync(_thisDeviceId, new TransferPlayBackOperation(_otherDeviceId), started.Version);

            transferred.AssertSuccess();
            Assert.Equal(_otherDeviceId, transferred.AssertSuccess<PlayBackSnapShot>().State.ActiveDeviceId);
            Assert.True(transferred.AssertSuccess<PlayBackSnapShot>().State.IsPlaying);
            Assert.True(transferred.AssertSuccess<PlayBackSnapShot>().State.PositionRevision > started.State.PositionRevision);
            Assert.Equal(started.State.CurrentEntryId, transferred.AssertSuccess<PlayBackSnapShot>().State.CurrentEntryId);
            await _eventBus.Received().PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
            await _eventBus.Received().PublishAsync(new PlayBackTrackChangedEvent(UserId, transferred.AssertSuccess<PlayBackSnapShot>().Version), Token);
        }

        [Fact]
        public async Task Transfer_WhilePaused_KeepsPlaybackPaused()
        {
            await SeedDeviceAsync(_thisDeviceId);
            await SeedDeviceAsync(_otherDeviceId);
            var started = await StartOnAsync(_thisDeviceId);
            var entryId = started.State.CurrentEntryId ?? throw new InvalidOperationException("Expected an entry.");
            var paused = await ExecuteAsync(_thisDeviceId, new SetPlayingPlayBackOperation(entryId, IsPlaying: false), started.Version);

            var transferred = await ExecuteAsync(_thisDeviceId, new TransferPlayBackOperation(_otherDeviceId), paused.AssertSuccess<PlayBackSnapShot>().Version);

            transferred.AssertSuccess();
            Assert.False(transferred.AssertSuccess<PlayBackSnapShot>().State.IsPlaying);
            Assert.Equal(_otherDeviceId, transferred.AssertSuccess<PlayBackSnapShot>().State.ActiveDeviceId);
        }

        [Fact]
        public async Task Transfer_ToTheActiveDevice_DoesNotAdvanceTheRevision()
        {
            await SeedDeviceAsync(_thisDeviceId);
            var started = await StartOnAsync(_thisDeviceId);

            var transferred = await ExecuteAsync(_thisDeviceId, new TransferPlayBackOperation(_thisDeviceId), started.Version);

            transferred.AssertSuccess();
            Assert.Equal(started.State.PositionRevision, transferred.AssertSuccess<PlayBackSnapShot>().State.PositionRevision);
        }

        [Fact]
        public async Task Transfer_ToAnUnknownOrOfflineDevice_IsRejectedWithoutChangingTheSession()
        {
            await SeedDeviceAsync(_thisDeviceId);
            await SeedDeviceAsync(_otherDeviceId, secondsSinceLastSeen: 600);
            var started = await StartOnAsync(_thisDeviceId);

            var offline = await ExecuteAsync(_thisDeviceId, new TransferPlayBackOperation(_otherDeviceId), started.Version);
            var unknown = await ExecuteAsync(_thisDeviceId, new TransferPlayBackOperation(Guid.NewGuid()), started.Version);

            Assert.IsAssignableFrom<Conflict>(offline.Value);
            Assert.IsAssignableFrom<Conflict>(unknown.Value);
            var snapshot = await SnapshotReader.GetAsync(UserId, Token);
            Assert.Equal(started.Version, snapshot.Version);
            Assert.Equal(_thisDeviceId, snapshot.State.ActiveDeviceId);
        }

        [Fact]
        public async Task Transfer_WithoutACurrentEntry_IsRejected()
        {
            await SeedDeviceAsync(_otherDeviceId);

            var transferred = await ExecuteAsync(_thisDeviceId, new TransferPlayBackOperation(_otherDeviceId), version: 0);

            Assert.IsAssignableFrom<Conflict>(transferred.Value);
        }

        [Fact]
        public async Task Transfer_ProjectsTheElapsedPositionOfAPlayingSession()
        {
            await SeedDeviceAsync(_otherDeviceId);
            var state = new PlayBackState
            {
                Items = [new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track)],
                ActiveDeviceId = _thisDeviceId,
                IsPlaying = true,
                PositionSeconds = 10,
                UpdatedAt = TestClock.Now.AddSeconds(-5)
            };
            state.CurrentEntryId = state.Items[0].Id;
            var command = new PlayBackCommand(Guid.NewGuid(), 0, _thisDeviceId, new TransferPlayBackOperation(_otherDeviceId));

            var result = _queue.Apply(state, command, [], TestClock.Now);

            result.AssertSuccess();
            Assert.InRange(state.PositionSeconds, 14.9, 16);
            Assert.True(state.IsPlaying);
        }

        [Fact]
        public async Task Start_KeepsAnOnlineRemoteActiveDevice()
        {
            await SeedDeviceAsync(_thisDeviceId);
            await SeedDeviceAsync(_otherDeviceId);
            var first = await StartOnAsync(_otherDeviceId);
            var trackId = await SeedTrackAsync();

            var restarted = await ExecuteAsync(
                _thisDeviceId,
                new StartPlayBackOperation(new TrackPlayBackContext(trackId), new BeginningPlayBackStart()),
                first.Version);

            restarted.AssertSuccess();
            Assert.Equal(_otherDeviceId, restarted.AssertSuccess<PlayBackSnapShot>().State.ActiveDeviceId);
            Assert.True(restarted.AssertSuccess<PlayBackSnapShot>().State.IsPlaying);
        }

        [Fact]
        public async Task Start_ClaimsOwnershipWhenTheActiveDeviceIsOfflineOrUnregistered()
        {
            await SeedDeviceAsync(_thisDeviceId);
            await SeedDeviceAsync(_otherDeviceId, secondsSinceLastSeen: 600);
            var first = await StartOnAsync(_otherDeviceId);
            var trackId = await SeedTrackAsync();

            var restarted = await ExecuteAsync(
                _thisDeviceId,
                new StartPlayBackOperation(new TrackPlayBackContext(trackId), new BeginningPlayBackStart()),
                first.Version);

            restarted.AssertSuccess();
            Assert.Equal(_thisDeviceId, restarted.AssertSuccess<PlayBackSnapShot>().State.ActiveDeviceId);
            await _eventBus.Received().PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
        }

        [Fact]
        public async Task TakeOver_ChangingTheActiveDevice_PublishesADevicesChange()
        {
            var started = await StartOnAsync(_otherDeviceId);
            _eventBus.ClearReceivedCalls();

            var takenOver = await ExecuteAsync(_thisDeviceId, new TakeOverPlayBackOperation(), started.Version);

            takenOver.AssertSuccess();
            Assert.Equal(_thisDeviceId, takenOver.AssertSuccess<PlayBackSnapShot>().State.ActiveDeviceId);
            await _eventBus.Received(1).PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
        }

        [Fact]
        public async Task OrdinaryCommands_DoNotPublishDevicesChanges()
        {
            var started = await StartOnAsync(_thisDeviceId);
            _eventBus.ClearReceivedCalls();

            var cleared = await ExecuteAsync(_thisDeviceId, new ClearPlayBackOperation(), started.Version);

            cleared.AssertSuccess();
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<PlayBackDevicesChangedEvent>(), Token);
        }
    }
}
