using MassTransit;
using MassTransit.Courier.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit;
using Musify.Infrastructure.MassTransit.Consumers;
using Musify.Infrastructure.MassTransit.RoutingSlip;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class FailedPictureChangeTests
    {
        const string OriginalKey = "uploads/1/Pictures/new-original.webp";

        static readonly ImageSize _size = new ImageSize("resized", 16, 16);

        static async Task<ConsumeContext<RoutingSlipFaulted>> ConsumeFaultAsync(
            IDictionary<string, object> variables,
            string failedActivity)
        {
            var exception = Substitute.For<ActivityException>();
            exception.Name.Returns(failedActivity);
            var message = Substitute.For<RoutingSlipFaulted>();
            message.Variables.Returns(variables);
            message.ActivityExceptions.Returns([exception]);
            var context = Substitute.For<ConsumeContext<RoutingSlipFaulted>>();
            context.Message.Returns(message);
            context.CancellationToken.Returns(TestContext.Current.CancellationToken);

            await using var database = await TestDatabase.CreateAsync();
            await new ProcessingSlipFaultConsumer(database).Consume(context);

            return context;
        }

        static RoutingSlip BuildSlip(UploadIntentPurpose purpose)
        {
            var builder = new PictureWorkflowRoutingSlipBuilder(new WorkerConfiguration());
            var id = Guid.NewGuid();

            return purpose switch
            {
                UploadIntentPurpose.TrackPicture => builder.Build(
                    new ChangeTrackPictureEvent(id, "bucket", OriginalKey, _size, _size, _size), correlationId: null).Build(),
                UploadIntentPurpose.AlbumPicture => builder.Build(
                    new ChangeAlbumPictureEvent(id, "bucket", OriginalKey, _size, _size, _size), correlationId: null).Build(),
                UploadIntentPurpose.PlayListPicture => builder.Build(
                    new ChangePlayListPictureEvent(id, "bucket", OriginalKey, _size, _size, _size), correlationId: null).Build(),
                _ => throw new ArgumentOutOfRangeException(nameof(purpose))
            };
        }

        [Theory]
        [InlineData(UploadIntentPurpose.TrackPicture)]
        [InlineData(UploadIntentPurpose.AlbumPicture)]
        [InlineData(UploadIntentPurpose.PlayListPicture)]
        public async Task FailedPictureWorkflow_RequestsTheDeletionOfItsOriginal(UploadIntentPurpose purpose)
        {
            var context = await ConsumeFaultAsync(BuildSlip(purpose).Variables, ActivityNames.DownloadFile);

            await context.Received(1).Publish(
                new DeletePicturesEvent(purpose, null, OriginalKey, "new-original.webp", null, null, null),
                TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task FailedUpload_RequestsTheDeletionOfEverySizeTheWorkflowCouldHaveWritten()
        {
            var variables = BuildSlip(UploadIntentPurpose.AlbumPicture).Variables;
            variables[RoutingSlipVariableNames.Picture.SmallResizedFilePath] = Path.Combine("work", "a-small.webp");
            variables[RoutingSlipVariableNames.Picture.MediumResizedFilePath] = Path.Combine("work", "a-medium.webp");
            variables[RoutingSlipVariableNames.Picture.LargeResizedFilePath] = Path.Combine("work", "a-large.webp");

            var context = await ConsumeFaultAsync(variables, ActivityNames.UploadMedium);

            await context.Received(1).Publish(
                new DeletePicturesEvent(
                    UploadIntentPurpose.AlbumPicture,
                    null,
                    OriginalKey,
                    "new-original.webp",
                    "a-small.webp",
                    "a-medium.webp",
                    "a-large.webp"),
                TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task FailedCompensation_ReportsTheFailureAndRequestsTheDeletion()
        {
            var message = Substitute.For<RoutingSlipCompensationFailed>();
            message.Variables.Returns(BuildSlip(UploadIntentPurpose.PlayListPicture).Variables);
            var context = Substitute.For<ConsumeContext<RoutingSlipCompensationFailed>>();
            context.Message.Returns(message);
            await using var database = await TestDatabase.CreateAsync();

            await new ProcessingSlipFaultConsumer(database).Consume(context);

            await context.Received(1).Publish(Arg.Any<PlayListPictureProcessingFailed>(), Arg.Any<CancellationToken>());
            await context.Received(1).Publish(
                Arg.Is<DeletePicturesEvent>(deletion => deletion.OriginalKey == OriginalKey),
                Arg.Any<CancellationToken>());
        }

        [Theory]
        [InlineData(ActivityNames.CopyPictureToFinal, 1)]
        [InlineData(ActivityNames.PublishTrackPictureProcessingEvent, 0)]
        public async Task FailedSourceWorkflow_RequestsTheDeletionOfTheCopyOnlyWhenItWasNotUndone(
            string failedActivity, int expectedDeletions)
        {
            var message = new ChangeTrackPictureSourceEvent(
                Guid.NewGuid(), Guid.NewGuid(), "bucket", "temporal/1/upload.webp", OriginalKey, _size, _size, _size);
            var variables = new TrackPictureSourceRoutingSlipBuilder().Build(message, correlationId: null).Build().Variables;

            var context = await ConsumeFaultAsync(variables, failedActivity);

            await context.Received(expectedDeletions).Publish(
                new DeletePicturesEvent(UploadIntentPurpose.TrackPicture, null, OriginalKey, "new-original.webp", null, null, null),
                TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task FailedAudioWorkflow_RequestsTheDeletionOfItsFolder()
        {
            var variables = new AudioWorkflowRoutingSlipBuilder(new WorkerConfiguration())
                .Build(
                    new ChangeTrackAudioEvent(Guid.NewGuid(), "bucket", "original.mp3", "bucket", "Tracks/ProcessedAudios/folder"),
                    correlationId: null)
                .Build()
                .Variables;

            var context = await ConsumeFaultAsync(variables, ActivityNames.TransferFiles);

            await context.Received(1).Publish(new DeleteTrackAudioEvent("folder"), TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task WorkflowStartedByThePreviousVersion_StillReportsItsFailure()
        {
            var variables = BuildSlip(UploadIntentPurpose.AlbumPicture).Variables;
            variables.Remove(RoutingSlipVariableNames.Picture.OriginalKey);

            var context = await ConsumeFaultAsync(variables, ActivityNames.DownloadFile);

            await context.Received(1).Publish(Arg.Any<AlbumPictureProcessingFailed>(), Arg.Any<CancellationToken>());
            await context.DidNotReceive().Publish(Arg.Any<DeletePicturesEvent>(), Arg.Any<CancellationToken>());
        }
    }
}
