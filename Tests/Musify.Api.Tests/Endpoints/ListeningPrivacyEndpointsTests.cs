using System.Net;
using Musify.Api.Tests.TestSupport;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class ListeningPrivacyEndpointsTests(ApiTestFixture fixture)
    {
        CancellationToken Token => TestContext.Current.CancellationToken;

        [Theory]
        [InlineData("listening-history", HttpStatusCode.OK)]
        [InlineData("listening-stats", HttpStatusCode.OK)]
        [InlineData("last-listened-track", HttpStatusCode.NotFound)]
        public async Task ListeningData_IsOnlyForItsUser(string route, HttpStatusCode ownStatusCode)
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            await fixture.CreateUserAsync(userId, $"user-{userId}", Token);
            var strangerId = Random.Shared.NextInt64(1, long.MaxValue);
            await fixture.CreateUserAsync(strangerId, $"user-{strangerId}", Token);
            var path = $"/users/{userId}/{route}";

            var anonymous = await fixture.CreateAnonymousClient().GetAsync(path, Token);
            var stranger = await fixture.CreateAuthenticatedClient(strangerId).GetAsync(path, Token);
            var own = await fixture.CreateAuthenticatedClient(userId).GetAsync(path, Token);

            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, stranger.StatusCode);
            Assert.Equal(ownStatusCode, own.StatusCode);
        }
    }
}
