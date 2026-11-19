using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class WorkerConfigurationTests
    {
        [Fact]
        public void RelativeTemporaryRoot_IsNormalizedWithoutChangingExistingConfigurationKeys()
        {
            using var provider = CreateProvider("queue-temp");

            var configuration = provider.GetRequiredService<WorkerConfiguration>();

            Assert.Equal(Path.GetFullPath("queue-temp"), configuration.Routes.TemporaryFilesDirectory);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void EmptyTemporaryRoot_IsRejected(string directory)
        {
            using var provider = CreateProvider(directory);

            Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<WorkerConfiguration>());
        }

        static ServiceProvider CreateProvider(string directory)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MassTransit:Address"] = "rabbitmq://localhost",
                ["MassTransit:Username"] = "test",
                ["MassTransit:Password"] = "test",
                ["Workers:Routes:TemporaryFilesDirectory"] = directory
            } ).Build();
            var services = new ServiceCollection();
            services.AddMassTransitConsumers(configuration);

            return services.BuildServiceProvider(validateScopes: true);
        }
    }
}
