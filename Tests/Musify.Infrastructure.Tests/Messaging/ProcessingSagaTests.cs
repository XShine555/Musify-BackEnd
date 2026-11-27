using MassTransit;
using MassTransit.Courier.Contracts;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musify.Application.Events;
using Musify.Application.Shared;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;
using Musify.Infrastructure.MassTransit.Sagas;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class ProcessingSagaTests
    {
        [Fact]
        public async Task TrackCreation_StartsOneSlipAndCompletesAfterBothBranches()
        {
            var starts = 0;
            var services = new ServiceCollection();
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            services.AddSingleton<TimeProvider>(TestClock.Create());
            services.AddSingleton<CreateTrackRoutingSlipBuilder>();
            services.AddMassTransitTestHarness(registration =>
            {
                registration.AddSagaStateMachine<TrackProcessingStateMachine, TrackProcessingState>().InMemoryRepository();
                registration.UsingInMemory((context, bus) =>
                {
                    bus.ReceiveEndpoint("copy-file-in-bucket_execute", endpoint =>
                    {
                        endpoint.Handler<RoutingSlip>(_ =>
                        {
                            Interlocked.Increment(ref starts);
                            return Task.CompletedTask;
                        });
                    });

                    bus.UseInMemoryOutbox(context);
                    bus.ConfigureEndpoints(context);
                });
            });

            await using var provider = services.BuildServiceProvider(validateScopes: true);
            var harness = provider.GetRequiredService<ITestHarness>();
            harness.TestTimeout = TimeSpan.FromSeconds(10);
            await harness.Start();
            var saga = harness.GetSagaStateMachineHarness<TrackProcessingStateMachine, TrackProcessingState>();

            var trackId = Guid.NewGuid();
            var size = new ImageSize("pictures", 64, 64);
            var message = new CreateTrackResourcesEvent(trackId, Guid.NewGuid(), Guid.NewGuid(), "bucket",
                "picture", "final-picture", "audio", "final-audio", "processed", size, size, size);
            await harness.Bus.Publish(message, TestContext.Current.CancellationToken);

            Assert.NotNull(await saga.Exists(trackId, machine => machine.Processing));
            Assert.True(await harness.Consumed.Any<RoutingSlip>(cancellationToken: TestContext.Current.CancellationToken));

            var duplicateId = Guid.NewGuid();
            await harness.Bus.Publish(message, context => context.MessageId = duplicateId, TestContext.Current.CancellationToken);
            Assert.True(await saga.Consumed.Any<CreateTrackResourcesEvent>(received => received.Context.MessageId == duplicateId, cancellationToken: TestContext.Current.CancellationToken));
            Assert.Equal(1, Volatile.Read(ref starts));

            await harness.Bus.Publish(new TrackPictureProcessed(trackId), TestContext.Current.CancellationToken);
            Assert.True(await saga.Consumed.Any<TrackPictureProcessed>(cancellationToken: TestContext.Current.CancellationToken));
            Assert.NotNull(await saga.Exists(trackId, machine => machine.Processing));

            await harness.Bus.Publish(new TrackAudioProcessed(trackId), TestContext.Current.CancellationToken);
            Assert.Null(await saga.NotExists(trackId));
        }

        [Fact]
        public async Task AlbumCreation_RecordsFailureAndIgnoresLateSuccessAndDuplicateStart()
        {
            var services = new ServiceCollection();
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            services.AddSingleton<TimeProvider>(TestClock.Create());
            services.AddSingleton<AlbumPictureSourceRoutingSlipBuilder>();
            services.AddMassTransitTestHarness(registration =>
                registration.AddSagaStateMachine<AlbumProcessingStateMachine, AlbumProcessingState>().InMemoryRepository());

            await using var provider = services.BuildServiceProvider(validateScopes: true);
            var harness = provider.GetRequiredService<ITestHarness>();
            harness.TestTimeout = TimeSpan.FromSeconds(10);
            await harness.Start();
            var saga = harness.GetSagaStateMachineHarness<AlbumProcessingStateMachine, AlbumProcessingState>();
            var albumId = Guid.NewGuid();
            var size = new ImageSize("pictures", 64, 64);
            var message = new CreateAlbumResourcesEvent(albumId, Guid.NewGuid(), "bucket", "source", "final", size, size, size);

            await harness.Bus.Publish(message, TestContext.Current.CancellationToken);
            Assert.NotNull(await saga.Exists(albumId, machine => machine.Processing));

            await harness.Bus.Publish(new AlbumPictureProcessingFailed(albumId), TestContext.Current.CancellationToken);
            Assert.NotNull(await saga.Exists(albumId, machine => machine.Failed));
            Assert.True(await harness.Published.Any<AlbumProcessingFailed>(received => received.Context.Message.AlbumId == albumId, cancellationToken: TestContext.Current.CancellationToken));

            await harness.Bus.Publish(new AlbumPictureProcessed(albumId), TestContext.Current.CancellationToken);
            Assert.True(await saga.Consumed.Any<AlbumPictureProcessed>(cancellationToken: TestContext.Current.CancellationToken));

            var duplicateId = Guid.NewGuid();
            await harness.Bus.Publish(message, context => context.MessageId = duplicateId, TestContext.Current.CancellationToken);
            Assert.True(await saga.Consumed.Any<CreateAlbumResourcesEvent>(received => received.Context.MessageId == duplicateId, cancellationToken: TestContext.Current.CancellationToken));
            Assert.NotNull(await saga.Exists(albumId, machine => machine.Failed));
        }
    }
}
