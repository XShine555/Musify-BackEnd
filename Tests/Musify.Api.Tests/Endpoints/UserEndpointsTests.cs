using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.Tests.TestSupport;
using Musify.Application.Tracks.Responses;
using Musify.Application.Users.Responses;
using Musify.Domain.Entities.Listening;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class UserEndpointsTests(ApiTestFixture fixture)
    {
        static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        async Task SeedListenAsync(long userId, string trackTitle, DateTime listenedAt)
        {
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var owner = await database.Users.SingleAsync(u => u.Id == userId);
            var track = new Track
            {
                Title = trackTitle,
                NormalizedTitle = trackTitle.ToUpperInvariant(),
                OwnerUserId = owner.Id,
                Owner = owner
            };
            database.Tracks.Add(track);
            database.ListeningHistories.Add(new ListeningHistory
            {
                UserId = userId,
                TrackId = track.Id,
                ListenedAt = listenedAt
            });
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task PostUsers_IsNotAvailable()
        {
            var client = fixture.CreateAnonymousClient();
            var userId = Random.Shared.NextInt64(1, long.MaxValue);

            var response = await client.PostAsJsonAsync("/users", new { Id = userId, Name = "Jane Doe" }, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
            var stored = await client.GetAsync($"/users/{userId}", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, stored.StatusCode);
        }

        [Theory]
        [InlineData("/users?pageNumber=0")]
        [InlineData("/users?pageSize=0")]
        [InlineData("/users?pageSize=101")]
        [InlineData("/tracks?pageNumber=0")]
        [InlineData("/tracks?pageSize=1000000")]
        [InlineData("/albums?pageSize=101")]
        [InlineData("/playlists?pageSize=101")]
        public async Task PublicLists_InvalidPaging_ReturnValidationProblem(string path)
        {
            var response = await fixture.CreateAnonymousClient().GetAsync(path, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task PublicLists_LargestPage_IsAccepted()
        {
            var response = await fixture.CreateAnonymousClient().GetAsync("/tracks?pageSize=100", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task GetUserById_ExistingUser_ReturnsIt()
        {
            var client = fixture.CreateAnonymousClient();
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            await fixture.CreateUserAsync(userId, "Findable User", TestContext.Current.CancellationToken);

            var response = await client.GetAsync($"/users/{userId}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<UserApplicationResponse>(TestContext.Current.CancellationToken);
            Assert.Equal("Findable User", body?.Name);
        }

        [Fact]
        public async Task GetUserById_MissingUser_ReturnsNotFound()
        {
            var client = fixture.CreateAnonymousClient();

            var response = await client.GetAsync($"/users/{Random.Shared.NextInt64(1, long.MaxValue)}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task GetLastTrackListenedByUserId_HasHistory_ReturnsMostRecentTrack()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            var client = fixture.CreateAuthenticatedClient(userId);
            await fixture.CreateUserAsync(userId, $"user-{userId}", TestContext.Current.CancellationToken);
            await SeedListenAsync(userId, "Older listen", DateTime.UtcNow.AddMinutes(-10));
            await SeedListenAsync(userId, "Newer listen", DateTime.UtcNow);

            var response = await client.GetAsync($"/users/{userId}/last-listened-track", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<TrackApplicationResponse>(_jsonOptions, TestContext.Current.CancellationToken);
            Assert.Equal("Newer listen", body?.Title);
        }

        [Fact]
        public async Task GetLastTrackListenedByUserId_NoHistory_ReturnsNotFound()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            var client = fixture.CreateAuthenticatedClient(userId);
            await fixture.CreateUserAsync(userId, $"user-{userId}", TestContext.Current.CancellationToken);

            var response = await client.GetAsync($"/users/{userId}/last-listened-track", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }
}
