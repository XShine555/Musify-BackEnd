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
            await using var provider = await StartHarnessAsync<AlbumProcessingStateMachine, AlbumProcessingState, AlbumPictureSourceRoutingSlipBuilder>();
            var harness = provider.GetRequiredService<ITestHarness>();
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

        static async Task<ServiceProvider> StartHarnessAsync<TStateMachine, TState, TRoutingSlipBuilder>()
            where TStateMachine : class, SagaStateMachine<TState>
            where TState : class, SagaStateMachineInstance
            where TRoutingSlipBuilder : class
        {
            var services = new ServiceCollection();
            services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            services.AddSingleton<TimeProvider>(TestClock.Create());
            services.AddSingleton<TRoutingSlipBuilder>();
            services.AddMassTransitTestHarness(registration =>
                registration.AddSagaStateMachine<TStateMachine, TState>().InMemoryRepository());

            var provider = services.BuildServiceProvider(validateScopes: true);
            var harness = provider.GetRequiredService<ITestHarness>();
            harness.TestTimeout = TimeSpan.FromSeconds(10);
            await harness.Start();
            return provider;
        }

        [Fact]
        public async Task TrackCreation_AudioFailsAfterThePicture_ReportsTheFailureWithTheFilesToRemove()
        {
            await using var provider = await StartHarnessAsync<TrackProcessingStateMachine, TrackProcessingState, CreateTrackRoutingSlipBuilder>();
            var harness = provider.GetRequiredService<ITestHarness>();
            var saga = harness.GetSagaStateMachineHarness<TrackProcessingStateMachine, TrackProcessingState>();
            var trackId = Guid.NewGuid();
            var size = new ImageSize("pictures", 64, 64);

            await harness.Bus.Publish(
                new CreateTrackResourcesEvent(trackId, Guid.NewGuid(), Guid.NewGuid(), "bucket",
                    "picture", "final-picture", "audio", "final-audio", "processed", size, size, size),
                TestContext.Current.CancellationToken);
            Assert.NotNull(await saga.Exists(trackId, machine => machine.Processing));
            await harness.Bus.Publish(new TrackPictureProcessed(trackId), TestContext.Current.CancellationToken);
            Assert.True(await saga.Consumed.Any<TrackPictureProcessed>(cancellationToken: TestContext.Current.CancellationToken));

            await harness.Bus.Publish(new TrackAudioProcessingFailed(trackId), TestContext.Current.CancellationToken);
            Assert.NotNull(await saga.Exists(trackId, machine => machine.Failed));
            await harness.Bus.Publish(new TrackPictureProcessingFailed(trackId), TestContext.Current.CancellationToken);
            Assert.True(await saga.Consumed.Any<TrackPictureProcessingFailed>(cancellationToken: TestContext.Current.CancellationToken));

            Assert.NotNull(await saga.Exists(trackId, machine => machine.Failed));
            var expected = new TrackProcessingFailed(trackId, "bucket", "final-picture", "final-audio");
            Assert.True(await harness.Published.Any<TrackProcessingFailed>(
                failure => failure.Context.Message == expected, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task PlayListCreation_PictureProcessed_Completes()
        {
            await using var provider = await StartHarnessAsync<PlayListProcessingStateMachine, PlayListProcessingState, PlayListPictureSourceRoutingSlipBuilder>();
            var harness = provider.GetRequiredService<ITestHarness>();
            var saga = harness.GetSagaStateMachineHarness<PlayListProcessingStateMachine, PlayListProcessingState>();
            var playListId = Guid.NewGuid();

            await harness.Bus.Publish(CreatePlayListMessage(playListId), TestContext.Current.CancellationToken);
            Assert.NotNull(await saga.Exists(playListId, machine => machine.Processing));
            await harness.Bus.Publish(new PlayListPictureProcessed(playListId), TestContext.Current.CancellationToken);

            Assert.Null(await saga.NotExists(playListId));
        }

        [Fact]
        public async Task PlayListCreation_PictureFails_ReportsTheFailureAndIgnoresALateSuccess()
        {
            await using var provider = await StartHarnessAsync<PlayListProcessingStateMachine, PlayListProcessingState, PlayListPictureSourceRoutingSlipBuilder>();
            var harness = provider.GetRequiredService<ITestHarness>();
            var saga = harness.GetSagaStateMachineHarness<PlayListProcessingStateMachine, PlayListProcessingState>();
            var playListId = Guid.NewGuid();

            await harness.Bus.Publish(CreatePlayListMessage(playListId), TestContext.Current.CancellationToken);
            Assert.NotNull(await saga.Exists(playListId, machine => machine.Processing));
            await harness.Bus.Publish(new PlayListPictureProcessingFailed(playListId), TestContext.Current.CancellationToken);
            Assert.NotNull(await saga.Exists(playListId, machine => machine.Failed));
            await harness.Bus.Publish(new PlayListPictureProcessed(playListId), TestContext.Current.CancellationToken);
            Assert.True(await saga.Consumed.Any<PlayListPictureProcessed>(cancellationToken: TestContext.Current.CancellationToken));

            Assert.NotNull(await saga.Exists(playListId, machine => machine.Failed));
            var expected = new PlayListProcessingFailed(playListId, "bucket", "final");
            Assert.True(await harness.Published.Any<PlayListProcessingFailed>(
                failure => failure.Context.Message == expected, TestContext.Current.CancellationToken));
        }

        static CreatePlayListResourcesEvent CreatePlayListMessage(Guid playListId)
        {
            var size = new ImageSize("pictures", 64, 64);
            return new CreatePlayListResourcesEvent(playListId, Guid.NewGuid(), "bucket", "source", "final", size, size, size);
        }
    }
}
