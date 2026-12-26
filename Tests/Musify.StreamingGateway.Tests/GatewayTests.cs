using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Musify.StreamingGateway.Tests.TestSupport;
using Xunit;

namespace Musify.StreamingGateway.Tests
{
    /// <summary>
    /// The whole gateway on real sockets. The filer behind it has no authentication, so what the proxy sends matters
    /// as much as what the ticket check accepts.
    /// </summary>
    public sealed class GatewayTests : IAsyncLifetime
    {
        const string Prefix = "Tracks/ProcessedAudios/abc";

        const string BucketPath = "/buckets/webapi-storage";

        readonly RSA _rsa = RSA.Create(2048);

        readonly string _publicKeyPath = Path.GetTempFileName();

        RecordingFiler _filer = null!;

        WebApplicationFactory<Program> _gateway = null!;

        HttpClient _client = null!;

        public async ValueTask InitializeAsync()
        {
            await File.WriteAllTextAsync(_publicKeyPath, _rsa.ExportSubjectPublicKeyInfoPem());
            _filer = await RecordingFiler.StartAsync();
            _gateway = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["StreamTicket:PublicKeyPath"] = _publicKeyPath,
                        ["ReverseProxy:Clusters:seaweed-filer:Destinations:filer:Address"] = _filer.Address
                    })));
            _gateway.UseKestrel(0);
            _gateway.StartServer();
            _client = _gateway.CreateClient();
        }

        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            await _gateway.DisposeAsync();
            await _filer.DisposeAsync();
            _rsa.Dispose();
            File.Delete(_publicKeyPath);
        }

        // Fixed dates: the ticket check compares them with the system clock, which tests cannot replace.
        string IssueTicket(long? maxBytes)
        {
            var claims = new Dictionary<string, object> { ["prefix"] = Prefix };
            if (maxBytes.HasValue)
                claims["maxBytes"] = maxBytes.Value.ToString(CultureInfo.InvariantCulture);

            return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = "musify-webapi",
                Audience = "media-gateway",
                NotBefore = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                IssuedAt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Expires = new DateTime(2100, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Claims = claims,
                SigningCredentials = new SigningCredentials(new RsaSecurityKey(_rsa), SecurityAlgorithms.RsaSha256)
            });
        }

        async Task<HttpStatusCode> GetAsync(string path, long? maxBytes, string? range)
        {
            // Sends the path as written, as an attacker would. By default the client resolves the dot segments.
            var url = new Uri(
                $"{_client.BaseAddress?.GetLeftPart(UriPartial.Authority)}{path}?t={IssueTicket(maxBytes)}",
                new UriCreationOptions { DangerousDisablePathAndQueryCanonicalization = true });
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (range != null)
                request.Headers.Add("Range", range);

            using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            return response.StatusCode;
        }

        // What the filer opens: it decodes the path once and resolves the dot segments. A backslash is part of the name.
        static string ResolveAsFiler(string target)
        {
            var decoded = Uri.UnescapeDataString(target).Replace("\\", "%5C", StringComparison.Ordinal);

            return new Uri("http://filer" + decoded).AbsolutePath;
        }

        [Fact]
        public async Task ValidTicket_ForwardsTheObjectWithoutTheTicket()
        {
            var status = await GetAsync($"/media/{Prefix}/audio.m4a", maxBytes: null, range: null);

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal(new ForwardedRequest($"{BucketPath}/{Prefix}/audio.m4a", string.Empty), Assert.Single(_filer.Requests));
        }

        [Fact]
        public async Task NoTicket_IsRejectedBeforeTheFiler()
        {
            using var response = await _client.GetAsync($"/media/{Prefix}/audio.m4a", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Empty(_filer.Requests);
        }

        [Theory]
        [InlineData("../other/audio.m4a")]
        [InlineData("%2e%2e/other/audio.m4a")]
        [InlineData("..%2fother/audio.m4a")]
        [InlineData("..%2F..%2F..%2Fother/audio.m4a")]
        [InlineData("%2e%2e%2fother/audio.m4a")]
        [InlineData("%252e%252e%252fother/audio.m4a")]
        [InlineData("..%5cother/audio.m4a")]
        [InlineData("/../../other/audio.m4a")]
        public async Task TraversalInThePath_NeverReachesAnotherObject(string escape)
        {
            await GetAsync($"/media/{Prefix}/{escape}", maxBytes: null, range: null);

            Assert.All(_filer.Requests, request =>
                Assert.StartsWith($"{BucketPath}/{Prefix}/", ResolveAsFiler(request.Target), StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(null, "bytes=0-999")]
        [InlineData("bytes=0-", "bytes=0-999")]
        [InlineData("bytes=500-5000", "bytes=500-999")]
        [InlineData("bytes=-100", "bytes=0-999")]
        public async Task PreviewTicket_NeverAsksTheFilerForMoreThanTheLimit(string? requestedRange, string forwardedRange)
        {
            var status = await GetAsync($"/media/{Prefix}/audio.m4a", maxBytes: 1000, requestedRange);

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal(forwardedRange, Assert.Single(_filer.Requests).Range);
        }

        [Fact]
        public async Task PreviewTicket_RangeAfterTheLimit_IsRejectedBeforeTheFiler()
        {
            var status = await GetAsync($"/media/{Prefix}/audio.m4a", maxBytes: 1000, range: "bytes=1000-");

            Assert.Equal(HttpStatusCode.RequestedRangeNotSatisfiable, status);
            Assert.Empty(_filer.Requests);
        }
    }
}
