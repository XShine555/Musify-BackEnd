using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.DataTransferObjects.Users;
using Musify.Api.Tests.TestSupport;
using Musify.Domain.Entities.Notifications;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class NotificationEndpointsTests(ApiTestFixture fixture)
    {
        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task<long> CreateUserAsync()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            using var response = await fixture.CreateAnonymousClient()
                .PostAsJsonAsync("/users", new CreateUserRequest(userId, $"user-{userId}", null, null), Token);
            response.EnsureSuccessStatusCode();
            return userId;
        }

        async Task<Guid> CreateNotificationAsync(long recipientId, long actorId)
        {
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var notification = new Notification
            {
                RecipientUserId = recipientId,
                Type = NotificationType.CoAuthorRemoved,
                ActorUserId = actorId,
                ResourceKind = NotificationResourceKind.PlayList,
                ResourceId = Guid.NewGuid(),
                ResourceName = "Some PlayList",
                CreatedAt = DateTime.UtcNow
            };
            database.Notifications.Add(notification);
            await database.SaveChangesAsync(Token);
            return notification.Id;
        }

        async Task<int> UnreadCountAsync(long userId)
        {
            using var client = fixture.CreateAuthenticatedClient(userId);
            var response = await client.GetFromJsonAsync<JsonElement>("/notifications/unread-count", Token);
            return response.GetProperty("count").GetInt32();
        }

        [Theory]
        [InlineData("GET", "/notifications")]
        [InlineData("GET", "/notifications/unread-count")]
        [InlineData("POST", "/notifications/00000000-0000-0000-0000-000000000001/read")]
        [InlineData("POST", "/notifications/read-all")]
        public async Task Routes_Anonymous_ReturnUnauthorized(string method, string path)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);

            using var response = await fixture.CreateAnonymousClient().SendAsync(request, Token);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Get_ReturnsOnlyTheNotificationsOfTheCaller()
        {
            var recipientId = await CreateUserAsync();
            var actorId = await CreateUserAsync();
            var notificationId = await CreateNotificationAsync(recipientId, actorId);
            await CreateNotificationAsync(actorId, recipientId);

            using var client = fixture.CreateAuthenticatedClient(recipientId);
            var page = await client.GetFromJsonAsync<JsonElement>("/notifications", Token);

            var item = Assert.Single(page.GetProperty("items").EnumerateArray());
            Assert.Equal(notificationId, item.GetProperty("id").GetGuid());
            Assert.Equal(actorId.ToString(CultureInfo.InvariantCulture), item.GetProperty("actorUserId").GetString());
            Assert.Equal($"user-{actorId}", item.GetProperty("actorName").GetString());
            Assert.Equal("CoAuthorRemoved", item.GetProperty("type").GetString());
            Assert.Equal(JsonValueKind.Null, item.GetProperty("readAt").ValueKind);
        }

        [Fact]
        public async Task MarkRead_Recipient_ReducesTheUnreadCount()
        {
            var recipientId = await CreateUserAsync();
            var actorId = await CreateUserAsync();
            var notificationId = await CreateNotificationAsync(recipientId, actorId);
            await CreateNotificationAsync(recipientId, actorId);
            using var client = fixture.CreateAuthenticatedClient(recipientId);

            using var response = await client.PostAsync($"/notifications/{notificationId}/read", null, Token);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(1, await UnreadCountAsync(recipientId));
        }

        [Fact]
        public async Task MarkRead_AnotherUserOrMissingNotification_ReturnsNotFound()
        {
            var recipientId = await CreateUserAsync();
            var actorId = await CreateUserAsync();
            var notificationId = await CreateNotificationAsync(recipientId, actorId);
            using var actorClient = fixture.CreateAuthenticatedClient(actorId);

            using var foreign = await actorClient.PostAsync($"/notifications/{notificationId}/read", null, Token);
            using var missing = await actorClient.PostAsync($"/notifications/{Guid.NewGuid()}/read", null, Token);

            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Equal(1, await UnreadCountAsync(recipientId));
        }

        [Fact]
        public async Task MarkAllRead_ClearsTheCallerUnreadCountOnly()
        {
            var recipientId = await CreateUserAsync();
            var actorId = await CreateUserAsync();
            await CreateNotificationAsync(recipientId, actorId);
            await CreateNotificationAsync(recipientId, actorId);
            await CreateNotificationAsync(actorId, recipientId);
            using var client = fixture.CreateAuthenticatedClient(recipientId);

            using var response = await client.PostAsync("/notifications/read-all", null, Token);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(0, await UnreadCountAsync(recipientId));
            Assert.Equal(1, await UnreadCountAsync(actorId));
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            Assert.True(await database.Notifications.AnyAsync(
                notification => notification.RecipientUserId == recipientId && notification.ReadAt.HasValue,
                Token));
        }
    }
}
