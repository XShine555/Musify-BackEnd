using System.Net;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Musify.Api.Authentication;
using Musify.Api.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Authentication
{
    /// <summary>Uses the production JWT configuration. The other API tests authenticate with test headers.</summary>
    [Collection(ApiCollection.Name)]
    public sealed class JwtAuthenticationTests(ApiTestFixture fixture)
    {
        const string ProtectedPath = "/notifications/unread-count";

        const string AdministratorPath = "/admin/overview";

        const string HubNegotiationPath = "/playback/hub/negotiate?negotiateVersion=1";

        readonly long _userId = Random.Shared.NextInt64(1, long.MaxValue);

        CancellationToken Token => TestContext.Current.CancellationToken;

        SecurityTokenDescriptor ValidDescriptor => fixture.TokenIssuer.CreateDescriptor(_userId);

        async Task<HttpStatusCode> GetStatusAsync(SecurityTokenDescriptor descriptor, string path)
        {
            using var client = fixture.CreateTokenClient(TestTokenIssuer.CreateToken(descriptor));
            using var response = await client.GetAsync(path, Token);
            return response.StatusCode;
        }

        static void GrantAdministratorRole(SecurityTokenDescriptor descriptor) =>
            descriptor.Claims[ZitadelRoleClaims.ClaimType] = new Dictionary<string, object>
            {
                [RoleNames.Administrator] = new Dictionary<string, object> { ["1"] = "musify.test" }
            };

        async Task<HttpStatusCode> NegotiateAsync(string path)
        {
            using var response = await fixture.CreateAnonymousClient().PostAsync(path, content: null, Token);
            return response.StatusCode;
        }

        [Fact]
        public void ProfileRequest_HasAShortTimeLimit()
        {
            using var client = fixture.Services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(UserInfoClient));

            Assert.Equal(TimeSpan.FromSeconds(5), client.Timeout);
        }

        [Fact]
        public async Task ValidToken_IsAcceptedAndProvisionsTheUser()
        {
            var status = await GetStatusAsync(ValidDescriptor, ProtectedPath);

            Assert.Equal(HttpStatusCode.OK, status);
            await using var scope = fixture.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var user = await database.Users.SingleAsync(item => item.Id == _userId, Token);
            Assert.Equal(UserRole.Listener, user.Role);
        }

        [Theory]
        [InlineData(TestTokenIssuer.AdditionalIssuer, HttpStatusCode.OK)]
        [InlineData("https://auth.attacker.test", HttpStatusCode.Unauthorized)]
        public async Task Issuer_OnlyTheConfiguredOnesAreAccepted(string issuer, HttpStatusCode expected)
        {
            var descriptor = ValidDescriptor;
            descriptor.Issuer = issuer;

            Assert.Equal(expected, await GetStatusAsync(descriptor, ProtectedPath));
        }

        [Fact]
        public async Task TokenForAnotherAudience_IsRejected()
        {
            var descriptor = ValidDescriptor;
            descriptor.Audience = "another-application";

            Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(descriptor, ProtectedPath));
        }

        [Fact]
        public async Task ExpiredToken_IsRejected()
        {
            var descriptor = ValidDescriptor;
            descriptor.Expires = new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(descriptor, ProtectedPath));
        }

        [Fact]
        public async Task TokenSignedWithAnotherKey_IsRejected()
        {
            using var otherKey = RSA.Create(2048);
            var descriptor = ValidDescriptor;
            descriptor.SigningCredentials = new SigningCredentials(new RsaSecurityKey(otherKey), SecurityAlgorithms.RsaSha256);

            Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(descriptor, ProtectedPath));
        }

        [Fact]
        public async Task UnsignedToken_IsRejected()
        {
            var descriptor = ValidDescriptor;
            descriptor.SigningCredentials = null;

            Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(descriptor, ProtectedPath));
        }

        [Fact]
        public async Task AdministratorRoute_RequiresTheRoleInTheToken()
        {
            var administrator = ValidDescriptor;
            GrantAdministratorRole(administrator);

            Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(ValidDescriptor, AdministratorPath));
            Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(administrator, AdministratorPath));
        }

        [Fact]
        public async Task TokenInTheUrl_IsAcceptedOnlyByThePlayBackHub()
        {
            var token = TestTokenIssuer.CreateToken(ValidDescriptor);

            var hub = await NegotiateAsync($"{HubNegotiationPath}&access_token={token}");
            using var other = await fixture.CreateAnonymousClient().GetAsync($"{ProtectedPath}?access_token={token}", Token);

            Assert.Equal(HttpStatusCode.OK, hub);
            Assert.Equal(HttpStatusCode.Unauthorized, other.StatusCode);
        }

        [Fact]
        public async Task ExpiredTokenInTheUrl_IsRejectedByThePlayBackHub()
        {
            var descriptor = ValidDescriptor;
            descriptor.Expires = new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var token = TestTokenIssuer.CreateToken(descriptor);

            Assert.Equal(HttpStatusCode.Unauthorized, await NegotiateAsync($"{HubNegotiationPath}&access_token={token}"));
        }
    }
}
