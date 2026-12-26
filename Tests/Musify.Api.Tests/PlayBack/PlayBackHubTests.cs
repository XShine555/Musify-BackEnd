using System.Net.Http.Json;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Api.Tests.TestSupport;
using Musify.Application.Events;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Infrastructure.Persistence;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Api.Tests.PlayBack
{
    [Collection(ApiCollection.Name)]
    public sealed class PlayBackHubTests(ApiTestFixture fixture)
    {
        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task<long> CreateUserAsync()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            await fixture.CreateUserAsync(userId, $"hub-{userId}", Token);
            return userId;
        }

        async Task<HubTestClient> ConnectAsync(long userId)
        {
            var device = await HubTestClient.ConnectAsync(fixture, userId, Token);
            await device.ReadEventAsync("QueueSnapshot");
            return device;
        }

        Task PublishAsync<TEvent>(TEvent message)
            where TEvent : class =>
            fixture.Services.GetRequiredService<IBus>().Publish(message, Token);

        [Fact]
        public async Task Connection_ReceivesTheStateOfItsUser()
        {
            var userId = await CreateUserAsync();
            await using (var scope = fixture.Services.CreateAsyncScope())
            {
                var database = scope.ServiceProvider.GetRequiredService<Database>();
                database.PlayBackSessions.Add(new PlayBackSession { UserId = userId, Version = 7, UpdatedAt = TestClock.Now });
                await database.SaveChangesAsync(Token);
            }

            await using var device = await HubTestClient.ConnectAsync(fixture, userId, Token);
            var arguments = await device.ReadEventAsync("QueueSnapshot");

            Assert.Equal(7, arguments[0].GetProperty("version").GetInt64());
        }

        [Fact]
        public async Task QueueChange_ReachesOnlyItsUser()
        {
            var userId = await CreateUserAsync();
            var otherUserId = await CreateUserAsync();
            await using var device = await ConnectAsync(userId);
            await using var otherDevice = await ConnectAsync(otherUserId);

            await PublishAsync(new PlayBackTrackChangedEvent(userId, Version: 5));
            var change = await device.ReadEventAsync("QueueChanged");
            await PublishAsync(new PlayBackTrackChangedEvent(otherUserId, Version: 9));
            var firstChangeOfOtherUser = await otherDevice.ReadEventAsync("QueueChanged");

            Assert.Equal(5, change[0].GetInt64());
            Assert.Equal(9, firstChangeOfOtherUser[0].GetInt64());
        }

        [Fact]
        public async Task DevicesChange_ReachesOnlyItsUser()
        {
            var userId = await CreateUserAsync();
            var otherUserId = await CreateUserAsync();
            await using var device = await ConnectAsync(userId);
            await using var otherDevice = await ConnectAsync(otherUserId);

            await PublishAsync(new PlayBackDevicesChangedEvent(userId));
            await device.ReadEventAsync("DevicesChanged");

            // The next event of the other user is this one, so the change above never reached it.
            await PublishAsync(new PlayBackTrackChangedEvent(otherUserId, Version: 1));
            await otherDevice.ReadEventAsync("QueueChanged");
        }

        [Fact]
        public async Task Device_IsListedAfterItRegistersAndGoneAfterItLeaves()
        {
            var userId = await CreateUserAsync();
            var deviceId = Guid.NewGuid();
            using var client = fixture.CreateAuthenticatedClient(userId);
            await using var device = await ConnectAsync(userId);

            var registrationError = await device.InvokeAsync(
                "RegisterDevice", new RegisterPlayBackDeviceRequest(deviceId, "Chrome - Windows", PlayBackDeviceType.Web));
            var heartbeatError = await device.InvokeAsync("Heartbeat", deviceId);
            var registered = await client.GetFromJsonAsync<List<PlayBackDeviceResponse>>("/playback/devices", Token);
            var leavingError = await device.InvokeAsync("UnregisterDevice", deviceId);
            var remaining = await client.GetFromJsonAsync<List<PlayBackDeviceResponse>>("/playback/devices", Token);

            Assert.Null(registrationError);
            Assert.Null(heartbeatError);
            Assert.Null(leavingError);
            Assert.NotNull(registered);
            Assert.Equal(deviceId, Assert.Single(registered).Id);
            Assert.NotNull(remaining);
            Assert.Empty(remaining);
        }

        [Fact]
        public async Task Heartbeat_OfTheDeviceOfAnotherUser_IsRejected()
        {
            var deviceId = Guid.NewGuid();
            await using var owner = await ConnectAsync(await CreateUserAsync());
            await using var stranger = await ConnectAsync(await CreateUserAsync());
            await owner.InvokeAsync(
                "RegisterDevice", new RegisterPlayBackDeviceRequest(deviceId, "Desktop", PlayBackDeviceType.Desktop));

            var error = await stranger.InvokeAsync("Heartbeat", deviceId);

            Assert.Contains("The device is not registered.", error, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RegisterDevice_InvalidDevice_ReturnsTheReason()
        {
            await using var device = await ConnectAsync(await CreateUserAsync());

            var error = await device.InvokeAsync(
                "RegisterDevice", new RegisterPlayBackDeviceRequest(Guid.Empty, "Chrome", PlayBackDeviceType.Web));

            Assert.Contains("A device ID is required.", error, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Connection_WithoutANumericUserId_IsClosed()
        {
            await using var device = await HubTestClient.ConnectAsync(fixture, "not-a-number", Token);

            Assert.True(await device.IsClosedByServerAsync());
        }
    }
}
