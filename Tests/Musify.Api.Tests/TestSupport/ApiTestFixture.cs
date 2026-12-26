using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using MassTransit;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;
using Musify.Api.Authentication;
using Musify.Application.Contracts;
using Musify.Domain.Entities.Users;
using NSubstitute;
using Testcontainers.PostgreSql;
using Xunit;

namespace Musify.Api.Tests.TestSupport
{
    public sealed class ApiTestFixture : WebApplicationFactory<Program>, IAsyncLifetime
    {
        /// <summary>Keeps the RabbitMQ transport instead of the in-memory one.</summary>
        public const string RealBrokerSetting = "Tests:UseRealBroker";

        readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase("musify_api_test")
            .WithUsername("postgres")
            .WithPassword("postgres")
            .Build();

        public IStorageService StorageService { get; } = Substitute.For<IStorageService>();

        public IEventBus EventBus { get; } = Substitute.For<IEventBus>();

        public IStreamTicketService StreamTicketService { get; } = Substitute.For<IStreamTicketService>();

        public TestTokenIssuer TokenIssuer { get; } = new TestTokenIssuer();

        public async ValueTask InitializeAsync()
        {
            await _postgres.StartAsync();

            using var scope = Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Musify.Infrastructure.Persistence.Database>();
            await database.Database.MigrateAsync();
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            await _postgres.DisposeAsync();
            TokenIssuer.Dispose();
        }

        public async Task CreateUserAsync(long userId, string name, CancellationToken cancellationToken)
        {
            using var scope = Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Musify.Infrastructure.Persistence.Database>();
            database.Users.Add(new User { Id = userId, Name = name, NormalizedName = name.ToUpperInvariant() });
            await database.SaveChangesAsync(cancellationToken);
        }

        public HttpClient CreateAnonymousClient() => CreateClient();

        public HttpClient CreateAuthenticatedClient(long userId, string userName = "test-user")
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Add(FakeAuthenticationHandler.UserIdHeader, userId.ToString(CultureInfo.InvariantCulture));
            client.DefaultRequestHeaders.Add("X-Test-User-Name", userName);
            return client;
        }

        /// <summary>Sends a real token, which goes through the production JWT validation.</summary>
        public HttpClient CreateTokenClient(string token)
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(JwtBearerDefaults.AuthenticationScheme, token);
            return client;
        }

        public HttpClient CreateAdministratorClient(long userId, string userName = "test-admin")
        {
            var client = CreateAuthenticatedClient(userId, userName);
            client.DefaultRequestHeaders.Add(FakeAuthenticationHandler.UserRoleHeader, RoleNames.Administrator);
            return client;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                // Nothing listens on port 1. The usual ports are those of the development stack, which tests must not use.
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:ConnectionString"] = _postgres.GetConnectionString(),
                    ["Authentication:MetadataAddress"] = "https://auth.musify.test/.well-known/openid-configuration",
                    ["Authentication:IssuerAddress"] = TestTokenIssuer.Issuer,
                    ["Authentication:AdditionalIssuerAddresses:0"] = TestTokenIssuer.AdditionalIssuer,
                    ["Authentication:AudienceAddress"] = TestTokenIssuer.Audience,
                    ["Authentication:ClientId"] = "musify-api-test",
                    ["Authentication:AuthorizationEndpoint"] = "https://auth.musify.test/authorize",
                    ["Authentication:TokenEndpoint"] = "https://auth.musify.test/token",
                    ["Authentication:Scopes:0"] = "openid",
                    ["StreamTicket:PrivateKeyPath"] = "unused-in-tests.pem",
                    ["OpenTelemetry:OtlpEndpoint"] = "http://localhost:1",
                    ["OTEL_SDK_DISABLED"] = "true",
                    ["MassTransit:Address"] = "rabbitmq://localhost:1",
                    ["MassTransit:Username"] = "guest",
                    ["MassTransit:Password"] = "guest",
                    ["InfrastructureStorage:Address"] = "http://localhost:1",
                    ["InfrastructureStorage:AccessKey"] = "unused-in-tests",
                    ["InfrastructureStorage:SecretAccessKey"] = "unused-in-tests",
                    ["InfrastructureStorage:ForcePathStyle"] = "true",
                    ["InfrastructureStorage:UseHttp"] = "true",
                    ["ApplicationStorage:Bucket"] = "musify-api-test",
                    ["StreamGateway:PublicBaseUrl"] = "http://stream.musify.test",
                });
            });

            // The tests never join the queues of a local broker. One that needs a broker starts its own and says so.
            builder.ConfigureServices((context, services) =>
            {
                if (!context.Configuration.GetValue<bool>(RealBrokerSetting))
                    services.AddMassTransitTestHarness();
            });

            builder.ConfigureTestServices(services =>
            {
                services.Replace(ServiceDescriptor.Singleton(StorageService));
                services.Replace(ServiceDescriptor.Scoped(_ => EventBus));
                services.Replace(ServiceDescriptor.Singleton(StreamTicketService));

                services
                    .AddAuthentication(FakeAuthenticationHandler.SchemeName)
                    .AddScheme<AuthenticationSchemeOptions, FakeAuthenticationHandler>(
                        FakeAuthenticationHandler.SchemeName,
                        options => options.ForwardDefaultSelector = SelectScheme);

                // The signing keys come from memory and the profile request gets no answer: no call leaves the test.
                services.Configure<JwtBearerOptions>(
                    JwtBearerDefaults.AuthenticationScheme,
                    options => options.ConfigurationManager = TokenIssuer.CreateConfigurationManager());
                services.ConfigureHttpClientDefaults(client =>
                    client.ConfigurePrimaryHttpMessageHandler(() => new UnavailableServerHandler()));
            });
        }

        // A request that carries a token is validated as in production. The others use the test headers.
        static string? SelectScheme(HttpContext context)
        {
            var hasToken = context.Request.Headers.ContainsKey(HeaderNames.Authorization)
                || context.Request.Query.ContainsKey("access_token");

            return hasToken ? JwtBearerDefaults.AuthenticationScheme : null;
        }

        sealed class UnavailableServerHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }

    [CollectionDefinition(Name)]
    public sealed class ApiCollection : ICollectionFixture<ApiTestFixture>
    {
        public const string Name = "Api";
    }
}
