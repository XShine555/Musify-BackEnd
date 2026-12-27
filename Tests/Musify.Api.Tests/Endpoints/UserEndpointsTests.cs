using System.Net;
using System.Net.Http.Json;
using Musify.Api.Tests.TestSupport;
using Musify.Application.Users.Responses;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class UserEndpointsTests(ApiTestFixture fixture)
    {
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
    }
}
