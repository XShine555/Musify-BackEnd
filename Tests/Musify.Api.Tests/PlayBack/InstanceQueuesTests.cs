using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Musify.Api.Tests.TestSupport;
using Xunit;

namespace Musify.Api.Tests.PlayBack
{
    [Collection(ApiCollection.Name)]
    public sealed class InstanceQueuesTests(ApiTestFixture fixture)
    {
        const string UserName = "musify-test";

        const string Password = "musify-test-password";

        CancellationToken Token => TestContext.Current.CancellationToken;

        [Fact]
        public async Task QueuesOfAnInstance_DisappearWithIt()
        {
            await using var rabbit = new ContainerBuilder("rabbitmq:4-management-alpine")
                .WithName($"tmp-review-{Guid.NewGuid():N}")
                .WithEnvironment("RABBITMQ_DEFAULT_USER", UserName)
                .WithEnvironment("RABBITMQ_DEFAULT_PASS", Password)
                .WithPortBinding(5672, assignRandomHostPort: true)
                .WithPortBinding(15672, assignRandomHostPort: true)
                .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server startup complete"))
                .Build();
            await rabbit.StartAsync(Token);

            using var management = new HttpClient
            {
                BaseAddress = new Uri($"http://{rabbit.Hostname}:{rabbit.GetMappedPublicPort(15672)}/api/")
            };
            management.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{UserName}:{Password}")));

            var address = $"rabbitmq://{rabbit.Hostname}:{rabbit.GetMappedPublicPort(5672)}";
            var firstInstance = StartInstance(address);
            var secondInstance = StartInstance(address);

            // Each instance has a queue for each of its two consumers, even on the same machine.
            await WaitForInstanceNamesAsync(management, "queues", expectedCount: 4);

            await firstInstance.DisposeAsync();
            await WaitForInstanceNamesAsync(management, "queues", expectedCount: 2);

            await secondInstance.DisposeAsync();
            await WaitForInstanceNamesAsync(management, "queues", expectedCount: 0);
            await WaitForInstanceNamesAsync(management, "exchanges", expectedCount: 0);
        }

        WebApplicationFactory<Program> StartInstance(string rabbitAddress)
        {
            var instance = fixture.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [ApiTestFixture.RealBrokerSetting] = "true",
                    ["MassTransit:Address"] = rabbitAddress,
                    ["MassTransit:Username"] = UserName,
                    ["MassTransit:Password"] = Password
                })));
            instance.CreateClient().Dispose();

            return instance;
        }

        async Task WaitForInstanceNamesAsync(HttpClient management, string resource, int expectedCount)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(1));

            while (true)
            {
                var resources = await management.GetFromJsonAsync<JsonElement[]>(resource, timeout.Token) ?? [];
                var count = resources
                    .Select(item => item.GetProperty("name").GetString() ?? string.Empty)
                    .Count(name => name.StartsWith("api-", StringComparison.Ordinal));
                if (count == expectedCount)
                    return;

                await Task.Delay(250, timeout.Token);
            }
        }
    }
}
