using MassTransit;
using MassTransit.Courier.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit;
using Musify.Infrastructure.MassTransit.Consumers;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class FailedPictureChangeTests
    {
        const string OriginalKey = "uploads/1/Pictures/new-original.webp";

        static readonly ImageSize _size = new ImageSize("resized", 16, 16);

        static async Task<ConsumeContext<RoutingSlipFaulted>> ConsumeFaultAsync(IDictionary<string, object> variables)
        {
            var message = Substitute.For<RoutingSlipFaulted>();
            message.Variables.Returns(variables);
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
            var context = await ConsumeFaultAsync(BuildSlip(purpose).Variables);

            await context.Received(1).Publish(
                new DeletePicturesEvent(purpose, null, OriginalKey, "new-original.webp", null, null, null),
                TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task WorkflowStartedByThePreviousVersion_StillReportsItsFailure()
        {
            var variables = BuildSlip(UploadIntentPurpose.AlbumPicture).Variables;
            variables.Remove(RoutingSlipVariableNames.Picture.OriginalKey);

            var context = await ConsumeFaultAsync(variables);

            await context.Received(1).Publish(Arg.Any<AlbumPictureProcessingFailed>(), Arg.Any<CancellationToken>());
            await context.DidNotReceive().Publish(Arg.Any<DeletePicturesEvent>(), Arg.Any<CancellationToken>());
        }
    }
}
