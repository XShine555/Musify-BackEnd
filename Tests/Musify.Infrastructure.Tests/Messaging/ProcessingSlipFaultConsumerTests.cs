using MassTransit;
using MassTransit.Courier.Contracts;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Events;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.MassTransit;
using Musify.Infrastructure.MassTransit.Consumers;
using NSubstitute;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class ProcessingSlipFaultConsumerTests
    {
        [Fact]
        public async Task AlbumFailure_PublishesItsMissingTerminalEvent()
        {
            await using var database = await TestDatabase.CreateAsync();
            var id = Guid.NewGuid();
            var context = CreateContext("AlbumPicture", id.ToString());

            await new ProcessingSlipFaultConsumer(database).Consume(context);

            await context.Received(1).Publish(
                new AlbumPictureProcessingFailed(id), TestContext.Current.CancellationToken);
        }

        [Theory]
        [InlineData("TrackSource")]
        [InlineData("TrackPicture")]
        [InlineData("TrackAudio")]
        [InlineData("PlayListPicture")]
        public async Task KnownWorkflow_PublishesTheMatchingFailure(string kind)
        {
            await using var database = await TestDatabase.CreateAsync();
            var id = Guid.NewGuid();
            var context = CreateContext(kind, id.ToString());

            await new ProcessingSlipFaultConsumer(database).Consume(context);

            if (kind == "TrackAudio")
            {
                await context.Received(1).Publish(new TrackAudioProcessingFailed(id), TestContext.Current.CancellationToken);
            }
            else if (kind == "PlayListPicture")
            {
                await context.Received(1).Publish(new PlayListPictureProcessingFailed(id), TestContext.Current.CancellationToken);
            }
            else
            {
                await context.Received(1).Publish(new TrackPictureProcessingFailed(id), TestContext.Current.CancellationToken);
            }
        }

        [Theory]
        [InlineData("TrackSource", ProcessingStatus.Failed, ProcessingStatus.Failed)]
        [InlineData("TrackPicture", ProcessingStatus.Failed, ProcessingStatus.Pending)]
        [InlineData("TrackAudio", ProcessingStatus.Pending, ProcessingStatus.Failed)]
        public async Task TrackFailure_IsStoredOnlyInTheWorkThatFailed(
            string kind, ProcessingStatus expectedPictures, ProcessingStatus expectedAudio)
        {
            await using var database = await TestDatabase.CreateAsync();
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, pictures: TestEntities.PendingPictures(), audio: TestEntities.PendingAudio());
            database.AddRange(owner, track);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            await new ProcessingSlipFaultConsumer(database).Consume(CreateContext(kind, track.Id.ToString()));

            await using var reader = database.OpenReader();
            var stored = await reader.Tracks.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(expectedPictures, stored.Pictures.ProcessingStatus);
            Assert.Equal(expectedAudio, stored.Audio.TranscodeStatus);
        }

        [Theory]
        [InlineData(null, "c04258ef-22c2-4f63-a6cb-252b91f688cb")]
        [InlineData("Unknown", "c04258ef-22c2-4f63-a6cb-252b91f688cb")]
        [InlineData("999", "c04258ef-22c2-4f63-a6cb-252b91f688cb")]
        [InlineData("AlbumPicture", "invalid")]
        [InlineData("AlbumPicture", "00000000-0000-0000-0000-000000000000")]
        public async Task InvalidMetadata_IsRejectedInsteadOfAcknowledged(string? kind, string subjectId)
        {
            await using var database = await TestDatabase.CreateAsync();
            var context = CreateContext(kind, subjectId);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                new ProcessingSlipFaultConsumer(database).Consume(context));
        }

        static ConsumeContext<RoutingSlipFaulted> CreateContext(string? kind, string subjectId)
        {
            var variables = new Dictionary<string, object>
            {
                [RoutingSlipVariableNames.Workflow.SubjectId] = subjectId
            };

            if (kind != null)
                variables[RoutingSlipVariableNames.Workflow.ProcessKind] = kind;

            var message = Substitute.For<RoutingSlipFaulted>();
            message.Variables.Returns(variables);

            var context = Substitute.For<ConsumeContext<RoutingSlipFaulted>>();
            context.Message.Returns(message);
            context.CancellationToken.Returns(TestContext.Current.CancellationToken);

            return context;
        }
    }
}
