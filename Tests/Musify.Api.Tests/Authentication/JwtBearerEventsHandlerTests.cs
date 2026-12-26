using System.Net;
using System.Security.Claims;
using System.Text;
using Mediator;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Api.Authentication;
using Musify.Application.Users;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using ISystemClock = Microsoft.Extensions.Internal.ISystemClock;

namespace Musify.Api.Tests.Authentication
{
    public sealed class JwtBearerEventsHandlerTests : IDisposable
    {
        const string Issuer = "https://auth.musify.test";

        const string Profile = """{"name":"Jane Doe","picture":"https://avatar.example/jane.png"}""";

        readonly IMediator _mediator = Substitute.For<IMediator>();

        readonly FakeTimeProvider _clock = TestClock.Create();

        readonly StubUserInfoHandler _userInfo = new StubUserInfoHandler { Body = Profile };

        readonly HttpClient _httpClient;

        readonly MemoryCache _cache;

        public JwtBearerEventsHandlerTests()
        {
            _httpClient = new HttpClient(_userInfo);
            _cache = new MemoryCache(new MemoryCacheOptions { Clock = new TestSystemClock(_clock) });
        }

        public void Dispose()
        {
            _httpClient.Dispose();
            _cache.Dispose();
        }

        async Task ValidateTokenAsync(params Claim[] claims)
        {
            var httpClientFactory = Substitute.For<IHttpClientFactory>();
            httpClientFactory.CreateClient(Arg.Any<string>()).Returns(_httpClient);
            var handler = new JwtBearerEventsHandler(
                _mediator,
                _cache,
                httpClientFactory,
                new AuthenticationConfiguration
                {
                    MetadataAddress = $"{Issuer}/.well-known/openid-configuration",
                    IssuerAddress = Issuer,
                    AudienceAddress = "musify",
                    ClientId = "musify",
                    AuthorizationEndpoint = $"{Issuer}/authorize",
                    TokenEndpoint = $"{Issuer}/token",
                    Scopes = ["openid"]
                },
                NullLogger<JwtBearerEventsHandler>.Instance);

            var httpContext = new DefaultHttpContext();
            httpContext.Request.Headers.Authorization = "Bearer token";
            var context = new TokenValidatedContext(
                httpContext,
                new AuthenticationScheme("Bearer", displayName: null, typeof(JwtBearerHandler)),
                new JwtBearerOptions())
            {
                Principal = new ClaimsPrincipal(new ClaimsIdentity(claims))
            };

            await handler.TokenValidated(context);
        }

        static Claim Subject => new Claim("sub", "42");

        static Claim AdministratorRole =>
            new Claim(ZitadelRoleClaims.ClaimType, $$$"""{"{{{RoleNames.Administrator}}}":{"1":"musify.test"}}""");

        Task ReceivedSyncAsync(int times, System.Linq.Expressions.Expression<Predicate<SyncUserCommand>> matches) =>
            _mediator.Received(times).Send(Arg.Is(matches), Arg.Any<CancellationToken>()).AsTask();

        [Fact]
        public async Task TokenValidated_ProfileReceived_SyncsIt()
        {
            await ValidateTokenAsync(Subject);

            await ReceivedSyncAsync(1, command =>
                command.Id == 42
                && command.Name == "Jane Doe"
                && command.ProfilePictureUrl == "https://avatar.example/jane.png"
                && command.Role == UserRole.Listener
                && command.HasIdentityProfile);
        }

        [Fact]
        public async Task TokenValidated_IdentityProviderFails_MarksTheProfileAsMissing()
        {
            _userInfo.Status = HttpStatusCode.ServiceUnavailable;

            await ValidateTokenAsync(Subject, new Claim("name", "Name In Token"));

            await ReceivedSyncAsync(1, command =>
                command.Id == 42 && command.Name == "Name In Token" && !command.HasIdentityProfile);
        }

        [Fact]
        public async Task TokenValidated_AdministratorRole_IsSynced()
        {
            await ValidateTokenAsync(Subject, AdministratorRole);

            await ReceivedSyncAsync(1, command => command.Role == UserRole.Administrator);
        }

        [Fact]
        public async Task TokenValidated_RoleChanged_SyncsAgainWithoutWaiting()
        {
            await ValidateTokenAsync(Subject, AdministratorRole);
            await ValidateTokenAsync(Subject);

            await ReceivedSyncAsync(1, command => command.Role == UserRole.Administrator);
            await ReceivedSyncAsync(1, command => command.Role == UserRole.Listener);
        }

        [Theory]
        [InlineData(HttpStatusCode.OK, 14 * 60, 1)]
        [InlineData(HttpStatusCode.OK, 16 * 60, 2)]
        [InlineData(HttpStatusCode.ServiceUnavailable, 20, 1)]
        [InlineData(HttpStatusCode.ServiceUnavailable, 40, 2)]
        public async Task TokenValidated_RepeatedRequest_SyncsAgainOnlyWhenTheLastSyncIsOld(
            HttpStatusCode userInfoStatus, int elapsedSeconds, int expectedSyncs)
        {
            _userInfo.Status = userInfoStatus;

            await ValidateTokenAsync(Subject);
            _clock.Advance(TimeSpan.FromSeconds(elapsedSeconds));
            await ValidateTokenAsync(Subject);

            await ReceivedSyncAsync(expectedSyncs, command => command.Id == 42);
        }

        [Fact]
        public async Task TokenValidated_SyncFails_LetsTheRequestContinueAndTriesAgainOnTheNextOne()
        {
            _mediator.Send(Arg.Any<SyncUserCommand>(), Arg.Any<CancellationToken>())
                .ThrowsAsync(new InvalidOperationException("The database is down."));

            await ValidateTokenAsync(Subject);
            await ValidateTokenAsync(Subject);

            await ReceivedSyncAsync(2, command => command.Id == 42);
        }

        [Fact]
        public async Task TokenValidated_SubjectIsNotNumeric_DoesNotProvisionAUser()
        {
            await ValidateTokenAsync(new Claim("sub", "service-account"));

            await _mediator.DidNotReceive().Send(Arg.Any<SyncUserCommand>(), Arg.Any<CancellationToken>());
        }

        [Theory]
        [InlineData(Issuer, null)]
        [InlineData("https://192.0.2.10:8443", "192.0.2.10:8443")]
        public async Task TokenValidated_UserInfoRequest_NamesTheIssuerOnlyWhenItIsNotTheConfiguredOne(
            string tokenIssuer, string? expectedHost)
        {
            await ValidateTokenAsync(Subject, new Claim("iss", tokenIssuer));

            Assert.Equal($"{Issuer}/oidc/v1/userinfo", _userInfo.RequestedUrl);
            Assert.Equal(expectedHost, _userInfo.RequestedHost);
        }

        sealed class StubUserInfoHandler : HttpMessageHandler
        {
            public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

            public required string Body { get; init; }

            public string? RequestedUrl { get; private set; }

            public string? RequestedHost { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestedUrl = request.RequestUri?.ToString();
                RequestedHost = request.Headers.TryGetValues("x-zitadel-public-host", out var hosts) ? hosts.Single() : null;

                return Task.FromResult(new HttpResponseMessage(Status)
                {
                    Content = new StringContent(Body, Encoding.UTF8, "application/json")
                });
            }
        }

        sealed class TestSystemClock(TimeProvider timeProvider) : ISystemClock
        {
            public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
        }
    }
}
