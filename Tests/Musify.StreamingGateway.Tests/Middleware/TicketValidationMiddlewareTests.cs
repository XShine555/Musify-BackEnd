using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Musify.StreamingGateway.Authentication;
using Musify.StreamingGateway.Configuration;
using Musify.StreamingGateway.Middleware;
using Xunit;

namespace Musify.StreamingGateway.Tests.Middleware
{
    public sealed class TicketValidationMiddlewareTests : IDisposable
    {
        const string Prefix = "Tracks/ProcessedAudios/abc";

        readonly string _publicKeyPath = Path.GetTempFileName();

        readonly RSA _rsa = RSA.Create(2048);

        readonly StreamTicketValidationOptions _options;

        public TicketValidationMiddlewareTests()
        {
            File.WriteAllText(_publicKeyPath, _rsa.ExportSubjectPublicKeyInfoPem());
            _options = new StreamTicketValidationOptions
            {
                PublicKeyPath = _publicKeyPath,
                Audience = "media-gateway",
                Issuer = "musify-webapi",
            };
        }

        public void Dispose()
        {
            _rsa.Dispose();
            File.Delete(_publicKeyPath);
        }

        string IssueValidToken(string prefix = Prefix, long? maxBytes = null)
        {
            var claims = new Dictionary<string, object> { ["prefix"] = prefix };
            if (maxBytes != null)
                claims["maxBytes"] = maxBytes.Value.ToString(CultureInfo.InvariantCulture);

            return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = _options.Issuer,
                Audience = _options.Audience,
                NotBefore = DateTime.UtcNow.AddMinutes(-1),
                Expires = DateTime.UtcNow.AddMinutes(5),
                Claims = claims,
                SigningCredentials = new SigningCredentials(new RsaSecurityKey(_rsa), SecurityAlgorithms.RsaSha256),
            });
        }

        sealed record MiddlewareUnderTest(TicketValidationMiddleware Middleware, Func<bool> WasNextCalled);

        MiddlewareUnderTest CreateMiddleware()
        {
            var nextCalled = false;
            RequestDelegate next = _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            };
            var validator = new TicketValidator(Options.Create(_options));
            var middleware = new TicketValidationMiddleware(next, validator, Options.Create(_options), NullLogger<TicketValidationMiddleware>.Instance);
            return new MiddlewareUnderTest(middleware, () => nextCalled);
        }

        [Fact]
        public async Task InvokeAsync_PathOutsideMediaPrefix_PassesThroughWithoutValidatingATicket()
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = "/health";

            await middleware.InvokeAsync(context);

            Assert.True(wasNextCalled());
            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        }

        [Fact]
        public async Task InvokeAsync_NoTicket_ReturnsUnauthorized()
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = $"/media/{Prefix}/audio.m4a";

            await middleware.InvokeAsync(context);

            Assert.False(wasNextCalled());
            Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        }

        [Fact]
        public async Task InvokeAsync_ValidTicketAsQueryParameter_ForTheRequestedObject_PassesThroughAndStripsTheTicket()
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = $"/media/{Prefix}/audio.m4a";
            context.Request.QueryString = new QueryString($"?t={IssueValidToken()}&keep=1");

            await middleware.InvokeAsync(context);

            Assert.True(wasNextCalled());
            Assert.Equal("keep=1", context.Request.QueryString.Value?.TrimStart('?'));
        }

        [Fact]
        public async Task InvokeAsync_ValidTicketAsHeader_PassesThrough()
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = $"/media/{Prefix}/audio.m4a";
            context.Request.Headers["X-Stream-Ticket"] = IssueValidToken();

            await middleware.InvokeAsync(context);

            Assert.True(wasNextCalled());
        }

        [Fact]
        public async Task InvokeAsync_ObjectKeyOutsideAuthorizedPrefix_ReturnsForbidden()
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = "/media/Tracks/ProcessedAudios/someone-elses-track/audio.m4a";
            context.Request.QueryString = new QueryString($"?t={IssueValidToken()}");

            await middleware.InvokeAsync(context);

            Assert.False(wasNextCalled());
            Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        }

        [Theory]
        [InlineData($"/media/{Prefix}/../../etc/passwd")]
        [InlineData($"/media/{Prefix}/./audio.m4a")]
        public async Task InvokeAsync_PathTraversalSegment_ReturnsBadRequest(string path)
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = path;
            context.Request.QueryString = new QueryString($"?t={IssueValidToken()}");

            await middleware.InvokeAsync(context);

            Assert.False(wasNextCalled());
            Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        }

        [Fact]
        public async Task InvokeAsync_TicketPrefixExactlyMatchesTheRequestedObject_PassesThrough()
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = $"/media/{Prefix}";
            context.Request.QueryString = new QueryString($"?t={IssueValidToken()}");

            await middleware.InvokeAsync(context);

            Assert.True(wasNextCalled());
        }

        [Fact]
        public async Task InvokeAsync_TicketWithMaxBytes_NoRangeRequested_SynthesizesABoundedRange()
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = $"/media/{Prefix}/audio.m4a";
            context.Request.QueryString = new QueryString($"?t={IssueValidToken(maxBytes: 480_000)}");

            await middleware.InvokeAsync(context);

            Assert.True(wasNextCalled());
            Assert.Equal("bytes=0-479999", context.Request.Headers.Range.ToString());
        }

        [Fact]
        public async Task InvokeAsync_TicketWithMaxBytes_RangeWithinCap_ClampsTheEndOnly()
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = $"/media/{Prefix}/audio.m4a";
            context.Request.QueryString = new QueryString($"?t={IssueValidToken(maxBytes: 480_000)}");
            context.Request.Headers.Range = "bytes=1000-";

            await middleware.InvokeAsync(context);

            Assert.True(wasNextCalled());
            Assert.Equal("bytes=1000-479999", context.Request.Headers.Range.ToString());
        }

        [Fact]
        public async Task InvokeAsync_TicketWithMaxBytes_RangeStartsAtOrPastTheCap_ReturnsRangeNotSatisfiable()
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = $"/media/{Prefix}/audio.m4a";
            context.Request.QueryString = new QueryString($"?t={IssueValidToken(maxBytes: 480_000)}");
            context.Request.Headers.Range = "bytes=480000-";

            await middleware.InvokeAsync(context);

            Assert.False(wasNextCalled());
            Assert.Equal(StatusCodes.Status416RangeNotSatisfiable, context.Response.StatusCode);
        }

        [Theory]
        [InlineData("bytes=0-10,20-30")]
        [InlineData("garbage")]
        [InlineData("items=0-10")]
        [InlineData("bytes=-500")]
        public async Task InvokeAsync_TicketWithMaxBytes_UnsafeRange_IsReplacedByThePreviewWindow(string requestedRange)
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = $"/media/{Prefix}/audio.m4a";
            context.Request.QueryString = new QueryString($"?t={IssueValidToken(maxBytes: 480_000)}");
            context.Request.Headers.Range = requestedRange;

            await middleware.InvokeAsync(context);

            Assert.True(wasNextCalled());
            Assert.Equal("bytes=0-479999", context.Request.Headers.Range.ToString());
        }

        [Fact]
        public async Task InvokeAsync_TicketWithoutMaxBytes_LeavesTheRequestedRangeUntouched()
        {
            var (middleware, wasNextCalled) = CreateMiddleware();
            var context = new DefaultHttpContext();
            context.Request.Path = $"/media/{Prefix}/audio.m4a";
            context.Request.QueryString = new QueryString($"?t={IssueValidToken()}");
            context.Request.Headers.Range = "bytes=1000-2000";

            await middleware.InvokeAsync(context);

            Assert.True(wasNextCalled());
            Assert.Equal("bytes=1000-2000", context.Request.Headers.Range.ToString());
        }
    }
}
