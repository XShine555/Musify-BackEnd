using MassTransit;
using MassTransit.Courier.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit;
using Musify.Infrastructure.MassTransit.Consumers;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class RoutingSlipCleanupTests
    {
        [Fact]
        public async Task WorkflowDirectory_CanBeCleanedRepeatedly()
        {
            var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            var directory = Path.Combine(root, Guid.NewGuid().ToString());
            Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(Path.Combine(directory, "file.txt"), "data", TestContext.Current.CancellationToken);

            try
            {
                var consumer = CreateConsumer(root);
                var context = CreateContext(directory);

                await consumer.Consume(context);
                await consumer.Consume(context);

                Assert.False(Directory.Exists(directory));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public async Task OutsideRoot_IsRejectedAndPreserved()
        {
            var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            var outside = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(outside);

            try
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    CreateConsumer(root).Consume(CreateContext(outside)));
                Assert.True(Directory.Exists(outside));
            }
            finally
            {
                Directory.Delete(outside);
            }
        }

        [Fact]
        public async Task Cancellation_PreservesTheDirectory()
        {
            var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            var directory = Path.Combine(root, Guid.NewGuid().ToString());
            Directory.CreateDirectory(directory);

            try
            {
                using var cancellation = new CancellationTokenSource();
                await cancellation.CancelAsync();
                var context = CreateContext(directory);
                context.CancellationToken.Returns(cancellation.Token);

                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateConsumer(root).Consume(context));
                Assert.True(Directory.Exists(directory));
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        }

        static RoutingSlipCleanUpConsumer CreateConsumer(string root)
        {
            return new RoutingSlipCleanUpConsumer(
                new WorkerConfiguration { Routes = new WorkerRoutes { TemporaryFilesDirectory = root } },
                NullLogger<RoutingSlipCleanUpConsumer>.Instance);
        }

        static ConsumeContext<RoutingSlipCompleted> CreateContext(string directory)
        {
            var message = Substitute.For<RoutingSlipCompleted>();
            message.Variables.Returns(new Dictionary<string, object>
            {
                [RoutingSlipVariableNames.Workflow.TemporalDirectory] = directory
            } );

            var context = Substitute.For<ConsumeContext<RoutingSlipCompleted>>();
            context.Message.Returns(message);
            context.CancellationToken.Returns(TestContext.Current.CancellationToken);

            return context;
        }
    }
}
