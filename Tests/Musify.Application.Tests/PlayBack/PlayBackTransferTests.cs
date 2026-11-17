using ErrorOr;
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
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackTransferTests : HandlerTestBase
    {
        const long UserId = 1;

        readonly PlayBackQueue queue = new(TestConfigurations.PlayBack());
        readonly IEventBus eventBus = Substitute.For<IEventBus>();
        readonly Guid thisDeviceId = Guid.NewGuid();
        readonly Guid otherDeviceId = Guid.NewGuid();

        PlayBackStateStore StateStore => new(Database);
        PlayBackSnapShotReader SnapshotReader => new(Database, StateStore);
        PlayBackDeviceStore DeviceStore => new(Database, TestConfigurations.PlayBack());
        CancellationToken Token => TestContext.Current.CancellationToken;

        PlayBackCommandExecutor CommandExecutor => new(
            Database,
            new PlayBackContextResolver(Database, TestConfigurations.PlayBack()),
            queue,
            eventBus,
            StateStore,
            DeviceStore);

        async Task<ErrorOr<PlayBackSnapShot>> ExecuteAsync(Guid commandDeviceId, PlayBackOperation operation, long version)
        {
            var handler = new ExecutePlayBackCommandHandler(CommandExecutor, SnapshotReader);
            var command = new PlayBackCommand(Guid.NewGuid(), version, commandDeviceId, operation);

            return await handler.Handle(new ExecutePlayBackCommand(UserId, command), Token);
        }

        async Task SeedDeviceAsync(Guid deviceId, int secondsSinceLastSeen = 0)
        {
            var lastSeenAt = DateTime.UtcNow.AddSeconds(-secondsSinceLastSeen);

            await SeedAsync(new PlayBackDevice
            {
                UserId = UserId,
                DeviceId = deviceId,
                Name = "Device",
                Type = PlayBackDeviceType.Web,
                ConnectedAt = lastSeenAt,
                LastSeenAt = lastSeenAt
            } );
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

            Assert.False(started.IsError);

            return started.Value;
        }

        [Fact]
        public async Task Transfer_ToAnOnlineDevice_ChangesOwnerPreservesPlayingAndAdvancesRevision()
        {
            await SeedDeviceAsync(thisDeviceId);
            await SeedDeviceAsync(otherDeviceId);
            var started = await StartOnAsync(thisDeviceId);

            var transferred = await ExecuteAsync(thisDeviceId, new TransferPlayBackOperation(otherDeviceId), started.Version);

            Assert.False(transferred.IsError);
            Assert.Equal(otherDeviceId, transferred.Value.State.ActiveDeviceId);
            Assert.True(transferred.Value.State.IsPlaying);
            Assert.True(transferred.Value.State.PositionRevision > started.State.PositionRevision);
            Assert.Equal(started.State.CurrentEntryId, transferred.Value.State.CurrentEntryId);
            await eventBus.Received().PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
            await eventBus.Received().PublishAsync(new PlayBackTrackChangedEvent(UserId, transferred.Value.Version), Token);
        }

        [Fact]
        public async Task Transfer_WhilePaused_KeepsPlaybackPaused()
        {
            await SeedDeviceAsync(thisDeviceId);
            await SeedDeviceAsync(otherDeviceId);
            var started = await StartOnAsync(thisDeviceId);
            var entryId = started.State.CurrentEntryId ?? throw new InvalidOperationException("Expected an entry.");
            var paused = await ExecuteAsync(thisDeviceId, new SetPlayingPlayBackOperation(entryId, IsPlaying: false), started.Version);

            var transferred = await ExecuteAsync(thisDeviceId, new TransferPlayBackOperation(otherDeviceId), paused.Value.Version);

            Assert.False(transferred.IsError);
            Assert.False(transferred.Value.State.IsPlaying);
            Assert.Equal(otherDeviceId, transferred.Value.State.ActiveDeviceId);
        }

        [Fact]
        public async Task Transfer_ToTheActiveDevice_DoesNotAdvanceTheRevision()
        {
            await SeedDeviceAsync(thisDeviceId);
            var started = await StartOnAsync(thisDeviceId);

            var transferred = await ExecuteAsync(thisDeviceId, new TransferPlayBackOperation(thisDeviceId), started.Version);

            Assert.False(transferred.IsError);
            Assert.Equal(started.State.PositionRevision, transferred.Value.State.PositionRevision);
        }

        [Fact]
        public async Task Transfer_ToAnUnknownOrOfflineDevice_IsRejectedWithoutChangingTheSession()
        {
            await SeedDeviceAsync(thisDeviceId);
            await SeedDeviceAsync(otherDeviceId, secondsSinceLastSeen: 600);
            var started = await StartOnAsync(thisDeviceId);

            var offline = await ExecuteAsync(thisDeviceId, new TransferPlayBackOperation(otherDeviceId), started.Version);
            var unknown = await ExecuteAsync(thisDeviceId, new TransferPlayBackOperation(Guid.NewGuid()), started.Version);

            Assert.Equal(ErrorType.Conflict, offline.FirstError.Type);
            Assert.Equal(ErrorType.Conflict, unknown.FirstError.Type);
            var snapshot = await SnapshotReader.GetAsync(UserId, Token);
            Assert.Equal(started.Version, snapshot.Version);
            Assert.Equal(thisDeviceId, snapshot.State.ActiveDeviceId);
        }

        [Fact]
        public async Task Transfer_WithoutACurrentEntry_IsRejected()
        {
            await SeedDeviceAsync(otherDeviceId);

            var transferred = await ExecuteAsync(thisDeviceId, new TransferPlayBackOperation(otherDeviceId), version: 0);

            Assert.Equal(ErrorType.Conflict, transferred.FirstError.Type);
        }

        [Fact]
        public async Task Transfer_ProjectsTheElapsedPositionOfAPlayingSession()
        {
            await SeedDeviceAsync(otherDeviceId);
            var state = new PlayBackState
            {
                Items = [new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track)],
                ActiveDeviceId = thisDeviceId,
                IsPlaying = true,
                PositionSeconds = 10,
                UpdatedAt = DateTime.UtcNow.AddSeconds(-5)
            };
            state.CurrentEntryId = state.Items[0].Id;
            var command = new PlayBackCommand(Guid.NewGuid(), 0, thisDeviceId, new TransferPlayBackOperation(otherDeviceId));

            var result = queue.Apply(state, command, [], DateTime.UtcNow);

            Assert.False(result.IsError);
            Assert.InRange(state.PositionSeconds, 14.9, 16);
            Assert.True(state.IsPlaying);
        }

        [Fact]
        public async Task Start_KeepsAnOnlineRemoteActiveDevice()
        {
            await SeedDeviceAsync(thisDeviceId);
            await SeedDeviceAsync(otherDeviceId);
            var first = await StartOnAsync(otherDeviceId);
            var trackId = await SeedTrackAsync();

            var restarted = await ExecuteAsync(
                thisDeviceId,
                new StartPlayBackOperation(new TrackPlayBackContext(trackId), new BeginningPlayBackStart()),
                first.Version);

            Assert.False(restarted.IsError);
            Assert.Equal(otherDeviceId, restarted.Value.State.ActiveDeviceId);
            Assert.True(restarted.Value.State.IsPlaying);
        }

        [Fact]
        public async Task Start_ClaimsOwnershipWhenTheActiveDeviceIsOfflineOrUnregistered()
        {
            await SeedDeviceAsync(thisDeviceId);
            await SeedDeviceAsync(otherDeviceId, secondsSinceLastSeen: 600);
            var first = await StartOnAsync(otherDeviceId);
            var trackId = await SeedTrackAsync();

            var restarted = await ExecuteAsync(
                thisDeviceId,
                new StartPlayBackOperation(new TrackPlayBackContext(trackId), new BeginningPlayBackStart()),
                first.Version);

            Assert.False(restarted.IsError);
            Assert.Equal(thisDeviceId, restarted.Value.State.ActiveDeviceId);
            await eventBus.Received().PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
        }

        [Fact]
        public async Task TakeOver_ChangingTheActiveDevice_PublishesADevicesChange()
        {
            var started = await StartOnAsync(otherDeviceId);
            eventBus.ClearReceivedCalls();

            var takenOver = await ExecuteAsync(thisDeviceId, new TakeOverPlayBackOperation(), started.Version);

            Assert.False(takenOver.IsError);
            Assert.Equal(thisDeviceId, takenOver.Value.State.ActiveDeviceId);
            await eventBus.Received(1).PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
        }

        [Fact]
        public async Task OrdinaryCommands_DoNotPublishDevicesChanges()
        {
            var started = await StartOnAsync(thisDeviceId);
            eventBus.ClearReceivedCalls();

            var cleared = await ExecuteAsync(thisDeviceId, new ClearPlayBackOperation(), started.Version);

            Assert.False(cleared.IsError);
            await eventBus.DidNotReceive().PublishAsync(Arg.Any<PlayBackDevicesChangedEvent>(), Token);
        }
    }
}
