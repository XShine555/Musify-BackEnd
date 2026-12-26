using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit;
using Musify.Infrastructure.Persistence;
using Musify.Infrastructure.Services;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.TestSupport
{
    /// <summary>The worker with its production messaging registration, on a real broker, database and storage.</summary>
    public sealed class WorkerHostFixture : IAsyncLifetime
    {
        const string BrokerUser = "musify-test";

        const string BrokerPassword = "musify-test-password";

        readonly InfrastructureTestFixture _infrastructure;

        readonly string _temporaryDirectory = Directory.CreateTempSubdirectory("musify-worker-").FullName;

        readonly IContainer _rabbit = new ContainerBuilder("rabbitmq:4-management-alpine")
            .WithEnvironment("RABBITMQ_DEFAULT_USER", BrokerUser)
            .WithEnvironment("RABBITMQ_DEFAULT_PASS", BrokerPassword)
            .WithPortBinding(5672, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server startup complete"))
            .Build();

        IHost? _host;

        FlakyCopyS3Client? _s3;

        public WorkerHostFixture(InfrastructureTestFixture infrastructure)
        {
            _infrastructure = infrastructure;
        }

        public IServiceProvider Services => (_host ?? throw NotStarted()).Services;

        public FlakyCopyS3Client S3 => _s3 ?? throw NotStarted();

        static InvalidOperationException NotStarted() => new InvalidOperationException("The worker host is not started.");

        public async ValueTask InitializeAsync()
        {
            await _rabbit.StartAsync();

            _s3 = new FlakyCopyS3Client(_infrastructure.S3ServiceUrl);
            _host = CreateHost(_s3);
            await _host.StartAsync();
        }

        IHost CreateHost(IAmazonS3 s3)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:ConnectionString"] = _infrastructure.ConnectionString,
                ["MassTransit:Address"] = $"rabbitmq://{_rabbit.Hostname}:{_rabbit.GetMappedPublicPort(5672)}",
                ["MassTransit:Username"] = BrokerUser,
                ["MassTransit:Password"] = BrokerPassword,
                ["Workers:Routes:TemporaryFilesDirectory"] = _temporaryDirectory
            }).Build();

            return new HostBuilder().ConfigureServices(services =>
            {
                services.AddLogging(logging => logging.AddConsole().SetMinimumLevel(LogLevel.Warning));
                services.AddSingleton(new ApplicationStorageConfiguration { Bucket = InfrastructureTestFixture.S3Bucket });
                services.AddSingleton(new TrackConfiguration());
                services.AddSingleton(new PlayListConfiguration());
                services.AddSingleton(new AlbumConfiguration());
                services.AddSingleton(new InfrastructureStorageConfiguration
                {
                    Address = _infrastructure.S3ServiceUrl,
                    AccessKey = InfrastructureTestFixture.S3AccessKey,
                    SecretAccessKey = InfrastructureTestFixture.S3SecretKey,
                    ForcePathStyle = true,
                    UseHttp = true
                });
                services.AddSingleton(s3);
                services.AddScoped<IStorageService, StorageService>();
                services.AddPictureService(configuration);
                services.AddSingleton(Substitute.For<IAudioTranscoderService>());
                services.AddHttpClient();
                services.AddDatabase(configuration);
                services.AddMassTransitConsumers(configuration);
                services.AddScoped<IEventBus, MassTransitEventBus>();
                services.Configure<MassTransitHostOptions>(options => options.WaitUntilStarted = true);
            }).Build();
        }

        public async ValueTask DisposeAsync()
        {
            if (_host != null)
            {
                await _host.StopAsync(TimeSpan.FromSeconds(30));
                _host.Dispose();
            }

            _s3?.Dispose();
            await _rabbit.DisposeAsync();
            Directory.Delete(_temporaryDirectory, recursive: true);
        }
    }
}
