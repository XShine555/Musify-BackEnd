using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayBack;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackDeviceTests : HandlerTestBase
    {
        const long UserId = 1;

        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly Guid _deviceId = Guid.NewGuid();

        readonly FakeTimeProvider _registrationClock = TestClock.Create();

        PlayBackLeadership Leadership => new PlayBackLeadership(Database, DeviceStore, _eventBus, TestClock.Create());

        PlayBackDeviceStore DeviceStore => new PlayBackDeviceStore(Database, TestConfigurations.PlayBack(), TestClock.Create());

        CancellationToken Token => TestContext.Current.CancellationToken;

        RegisterPlayBackDeviceCommandHandler RegisterHandler => new RegisterPlayBackDeviceCommandHandler(Database, DeviceStore, Leadership, _eventBus, _registrationClock);

        async Task<RegisterPlayBackDeviceResult> RegisterAsync(
            string name = "Chrome - Windows",
            PlayBackDeviceType type = PlayBackDeviceType.Web,
            Guid? id = null,
            long userId = UserId)
        {
            return await RegisterHandler.Handle(
                new RegisterPlayBackDeviceCommand(userId, id ?? _deviceId, name, type),
                Token);
        }

        async Task AgeDeviceAsync(int seconds)
        {
            var device = await Database.PlayBackDevices.SingleAsync(Token);
            device.LastSeenAt = TestClock.Now.AddSeconds(-seconds);
            await Database.SaveChangesAsync(Token);
        }

        async Task<IReadOnlyList<PlayBackDeviceInfo>> ListAsync(long userId = UserId)
        {
            var handler = new GetPlayBackDevicesQueryHandler(Database, DeviceStore);

            return await handler.Handle(new GetPlayBackDevicesQuery(userId), Token);
        }

        [Fact]
        public async Task Register_CreatesTheDeviceWithATrimmedNameAndPublishesAChange()
        {
            var result = await RegisterAsync(name: "  Chrome - Windows  ");

            result.AssertSuccess();
            var device = await Database.PlayBackDevices.SingleAsync(Token);
            Assert.Equal("Chrome - Windows", device.Name);
            Assert.Equal(PlayBackDeviceType.Web, device.Type);
            await _eventBus.Received().PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
        }

        [Fact]
        public async Task Register_AgainWithTheSameValues_RefreshesPresenceWithoutPublishing()
        {
            await RegisterAsync();
            _eventBus.ClearReceivedCalls();
            await AgeDeviceAsync(seconds: 10);

            var result = await RegisterAsync();

            result.AssertSuccess();
            var device = await Database.PlayBackDevices.SingleAsync(Token);
            Assert.True(device.LastSeenAt > TestClock.Now.AddSeconds(-5));
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<PlayBackDevicesChangedEvent>(), Token);
        }

        [Fact]
        public async Task Register_WithAChangedNameOrType_PublishesAChange()
        {
            await RegisterAsync();
            _eventBus.ClearReceivedCalls();

            await RegisterAsync(name: "Firefox - Linux", type: PlayBackDeviceType.Desktop);

            var device = await Database.PlayBackDevices.SingleAsync(Token);
            Assert.Equal("Firefox - Linux", device.Name);
            Assert.Equal(PlayBackDeviceType.Desktop, device.Type);
            await _eventBus.Received(1).PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
        }

        [Fact]
        public async Task Register_AnOfflineDevice_PublishesThatItIsBackOnline()
        {
            await RegisterAsync();
            await AgeDeviceAsync(seconds: 600);
            _eventBus.ClearReceivedCalls();

            await RegisterAsync();

            await _eventBus.Received(1).PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
        }

        [Theory]
        [InlineData("", PlayBackDeviceType.Web)]
        [InlineData("   ", PlayBackDeviceType.Web)]
        [InlineData("Valid", PlayBackDeviceType.None)]
        [InlineData("Valid", (PlayBackDeviceType)99)]
        public async Task Register_RejectsInvalidNamesAndTypes(string name, PlayBackDeviceType type)
        {
            var result = await RegisterAsync(name: name, type: type);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
            Assert.Empty(Database.PlayBackDevices);
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<PlayBackDevicesChangedEvent>(), Token);
        }

        [Fact]
        public async Task Register_RejectsAnEmptyDeviceIdAndAnOverlongName()
        {
            var empty = await RegisterAsync(id: Guid.Empty);
            var overlong = await RegisterAsync(name: new string('a', PlayBackDevice.NameMaxLength + 1));

            Assert.IsAssignableFrom<ValidationFailed>(empty.Value);
            Assert.IsAssignableFrom<ValidationFailed>(overlong.Value);
        }

        [Fact]
        public async Task Refresh_UpdatesLastSeenWithoutPublishingForAnOnlineDevice()
        {
            await RegisterAsync();
            await AgeDeviceAsync(seconds: 20);
            _eventBus.ClearReceivedCalls();
            var handler = new RefreshPlayBackDevicePresenceCommandHandler(Database, DeviceStore, Leadership, _eventBus, TestClock.Create());

            var result = await handler.Handle(new RefreshPlayBackDevicePresenceCommand(UserId, _deviceId), Token);

            result.AssertSuccess();
            var device = await Database.PlayBackDevices.SingleAsync(Token);
            Assert.True(device.LastSeenAt > TestClock.Now.AddSeconds(-5));
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<PlayBackDevicesChangedEvent>(), Token);
        }

        [Fact]
        public async Task Refresh_AnOfflineDevice_PublishesAndAnUnknownDeviceIsNotFound()
        {
            await RegisterAsync();
            await AgeDeviceAsync(seconds: 600);
            _eventBus.ClearReceivedCalls();
            var handler = new RefreshPlayBackDevicePresenceCommandHandler(Database, DeviceStore, Leadership, _eventBus, TestClock.Create());

            var revived = await handler.Handle(new RefreshPlayBackDevicePresenceCommand(UserId, _deviceId), Token);
            var unknown = await handler.Handle(new RefreshPlayBackDevicePresenceCommand(UserId, Guid.NewGuid()), Token);

            revived.AssertSuccess();
            Assert.IsAssignableFrom<NotFound>(unknown.Value);
            await _eventBus.Received(1).PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
        }

        [Fact]
        public async Task Unregister_RemovesTheDeviceAndPublishesOnlyWhenItExisted()
        {
            await RegisterAsync();
            _eventBus.ClearReceivedCalls();
            var handler = new UnregisterPlayBackDeviceCommandHandler(Database, Leadership, _eventBus);

            var removed = await handler.Handle(new UnregisterPlayBackDeviceCommand(UserId, _deviceId), Token);
            var repeated = await handler.Handle(new UnregisterPlayBackDeviceCommand(UserId, _deviceId), Token);

            removed.AssertSuccess();
            repeated.AssertSuccess();
            Assert.Empty(Database.PlayBackDevices);
            await _eventBus.Received(1).PublishAsync(new PlayBackDevicesChangedEvent(UserId), Token);
        }

        async Task SeedSessionAsync(Guid activeDeviceId, bool isPlaying)
        {
            var session = await Database.PlayBackSessions.SingleOrDefaultAsync(session => session.UserId == UserId, Token);
            if (session == null)
            {
                session = new PlayBackSession { UserId = UserId };
                Database.PlayBackSessions.Add(session);
            }

            session.ActiveDeviceId = activeDeviceId;
            session.IsPlaying = isPlaying;
            session.UpdatedAt = TestClock.Now;
            await Database.SaveChangesAsync(Token);
        }

        [Fact]
        public async Task Refresh_ByAnotherDevice_PromotesItWhenTheLeaderIsOffline()
        {
            var leaderId = Guid.NewGuid();
            await RegisterAsync(id: leaderId);
            await RegisterAsync(id: _deviceId);
            await SeedSessionAsync(leaderId, isPlaying: false);
            var leader = await Database.PlayBackDevices.SingleAsync(device => device.DeviceId == leaderId, Token);
            leader.LastSeenAt = TestClock.Now.AddSeconds(-600);
            await Database.SaveChangesAsync(Token);
            _eventBus.ClearReceivedCalls();
            var handler = new RefreshPlayBackDevicePresenceCommandHandler(Database, DeviceStore, Leadership, _eventBus, TestClock.Create());

            var result = await handler.Handle(new RefreshPlayBackDevicePresenceCommand(UserId, _deviceId), Token);

            result.AssertSuccess();
            var session = await Database.PlayBackSessions.AsNoTracking().SingleAsync(Token);
            Assert.Equal(_deviceId, session.ActiveDeviceId);
            Assert.False(session.IsPlaying);
            await _eventBus.Received(1).PublishAsync(Arg.Any<PlayBackTrackChangedEvent>(), Token);
        }

        [Fact]
        public async Task Refresh_ByAnotherDevice_KeepsTheLeaderWhileItIsOnline()
        {
            var leaderId = Guid.NewGuid();
            await RegisterAsync(id: leaderId);
            await RegisterAsync(id: _deviceId);
            await SeedSessionAsync(leaderId, isPlaying: true);
            var handler = new RefreshPlayBackDevicePresenceCommandHandler(Database, DeviceStore, Leadership, _eventBus, TestClock.Create());

            await handler.Handle(new RefreshPlayBackDevicePresenceCommand(UserId, _deviceId), Token);

            var session = await Database.PlayBackSessions.AsNoTracking().SingleAsync(Token);
            Assert.Equal(leaderId, session.ActiveDeviceId);
            Assert.True(session.IsPlaying);
        }

        [Fact]
        public async Task Unregister_TheLeader_PromotesTheOtherOnlineDeviceAndPausesPlayBack()
        {
            var leaderId = Guid.NewGuid();
            await RegisterAsync(id: leaderId);
            await RegisterAsync(id: _deviceId);
            await SeedSessionAsync(leaderId, isPlaying: true);
            var handler = new UnregisterPlayBackDeviceCommandHandler(Database, Leadership, _eventBus);

            await handler.Handle(new UnregisterPlayBackDeviceCommand(UserId, leaderId), Token);

            var session = await Database.PlayBackSessions.AsNoTracking().SingleAsync(Token);
            Assert.Equal(_deviceId, session.ActiveDeviceId);
            Assert.False(session.IsPlaying);
        }

        [Fact]
        public async Task Unregister_TheLeader_WithNoOtherDevice_KeepsTheSession()
        {
            await RegisterAsync();
            await SeedSessionAsync(_deviceId, isPlaying: true);
            var handler = new UnregisterPlayBackDeviceCommandHandler(Database, Leadership, _eventBus);

            await handler.Handle(new UnregisterPlayBackDeviceCommand(UserId, _deviceId), Token);

            var session = await Database.PlayBackSessions.AsNoTracking().SingleAsync(Token);
            Assert.Equal(_deviceId, session.ActiveDeviceId);
        }

        [Fact]
        public async Task Register_WithoutAnActiveDevice_MakesTheOnlyDeviceTheLeader()
        {
            await SeedAsync(new PlayBackSession { UserId = UserId, UpdatedAt = TestClock.Now });

            await RegisterAsync();

            var session = await Database.PlayBackSessions.AsNoTracking().SingleAsync(Token);
            Assert.Equal(_deviceId, session.ActiveDeviceId);
            Assert.False(session.IsPlaying);
        }

        [Fact]
        public async Task Register_WithoutAPlayBackSession_MakesTheDeviceTheLeader()
        {
            await RegisterAsync();

            var session = await Database.PlayBackSessions.AsNoTracking().SingleAsync(Token);
            Assert.Equal(_deviceId, session.ActiveDeviceId);
        }

        [Fact]
        public async Task Unregister_CannotRemoveAnotherUsersDevice()
        {
            await RegisterAsync(userId: 2);
            var handler = new UnregisterPlayBackDeviceCommandHandler(Database, Leadership, _eventBus);

            await handler.Handle(new UnregisterPlayBackDeviceCommand(UserId, _deviceId), Token);

            Assert.Single(Database.PlayBackDevices);
        }

        [Fact]
        public async Task List_ReturnsOnlyOnlineDevicesOfTheUserWithTheActiveFlagAndStableOrder()
        {
            var secondId = Guid.NewGuid();
            var staleId = Guid.NewGuid();
            await RegisterAsync(name: "First", id: _deviceId);
            _registrationClock.Advance(TimeSpan.FromSeconds(1));
            await RegisterAsync(name: "Second", id: secondId, type: PlayBackDeviceType.Mobile);
            await RegisterAsync(name: "Stale", id: staleId);
            await RegisterAsync(name: "Other user", userId: 2);
            var stale = await Database.PlayBackDevices.SingleAsync(device => device.DeviceId == staleId, Token);
            stale.LastSeenAt = TestClock.Now.AddSeconds(-600);
            await SeedSessionAsync(secondId, isPlaying: false);

            var devices = await ListAsync();

            Assert.Equal(["First", "Second"], devices.Select(device => device.Name));
            Assert.False(devices[0].IsActive);
            Assert.True(devices[1].IsActive);
            Assert.Equal(PlayBackDeviceType.Mobile, devices[1].Type);
        }

        [Fact]
        public async Task List_WithoutASession_MarksTheOnlyDeviceAsActive()
        {
            await RegisterAsync();

            var devices = await ListAsync();

            Assert.True(Assert.Single(devices).IsActive);
        }

        [Fact]
        public async Task DeviceUnregisteredTwiceAtOnce_Succeeds()
        {
            await RegisterAsync();
            Database.SavingChanges += (_, _) => Database.PlayBackDevices.ExecuteDelete();

            var result = await new UnregisterPlayBackDeviceCommandHandler(Database, Leadership, _eventBus)
                .Handle(new UnregisterPlayBackDeviceCommand(UserId, _deviceId), Token);

            result.AssertSuccess();
        }

        PlayBackDevice CreateDevice(string name) => new PlayBackDevice
        {
            UserId = UserId,
            DeviceId = _deviceId,
            Name = name,
            Type = PlayBackDeviceType.Web,
            ConnectedAt = TestClock.Now,
            LastSeenAt = TestClock.Now
        };

        [Fact]
        public async Task Register_TheSameDeviceTwiceAtOnce_SucceedsAndKeepsOneDevice()
        {
            StoreBeforeNextSave(CreateDevice("First connection"));

            var result = await RegisterAsync(name: "Second connection");

            result.AssertSuccess();
            var device = await StoredData.PlayBackDevices.SingleAsync(Token);
            Assert.Equal("First connection", device.Name);
        }

        [Fact]
        public async Task Promotion_WhenAnotherDeviceCreatesTheSessionFirst_KeepsThatLeader()
        {
            var otherDeviceId = Guid.NewGuid();
            StoreBeforeNextSave(new PlayBackSession { UserId = UserId, ActiveDeviceId = otherDeviceId, UpdatedAt = TestClock.Now });

            await Leadership.PromoteIfLeaderIsUnavailableAsync(UserId, _deviceId, Token);

            var session = await StoredData.PlayBackSessions.SingleAsync(Token);
            Assert.Equal(otherDeviceId, session.ActiveDeviceId);
        }

        [Fact]
        public async Task Promotion_WhenACommandChangesTheSessionFirst_KeepsTheResultOfTheCommand()
        {
            var otherDeviceId = Guid.NewGuid();
            await SeedAsync(new PlayBackSession { UserId = UserId, Version = 3, UpdatedAt = TestClock.Now });
            OnNextSave(() => StoredData.PlayBackSessions.ExecuteUpdate(updates => updates
                .SetProperty(session => session.ActiveDeviceId, otherDeviceId)
                .SetProperty(session => session.Version, 4)));

            await Leadership.PromoteIfLeaderIsUnavailableAsync(UserId, _deviceId, Token);

            var session = await StoredData.PlayBackSessions.SingleAsync(Token);
            Assert.Equal(otherDeviceId, session.ActiveDeviceId);
            Assert.Equal(4, session.Version);
        }
    }
}
