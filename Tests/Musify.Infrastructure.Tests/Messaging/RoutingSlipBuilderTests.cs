using System.Text.Json;
using MassTransit.Courier.Contracts;
using Musify.Application.Configuration;
using Musify.Application.Events;
using Musify.Application.Shared;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.MassTransit;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Consumers;
using Musify.Infrastructure.MassTransit.RoutingSlip;
using Musify.Infrastructure.MassTransit.RoutingSlip.Builders;
using Xunit;

namespace Musify.Infrastructure.Tests.Messaging
{
    public sealed class RoutingSlipBuilderTests
    {
        static readonly ImageSize _small = new ImageSize("small", 64, 64);

        static readonly ImageSize _medium = new ImageSize("medium", 128, 128);

        static readonly ImageSize _large = new ImageSize("large", 256, 256);

        [Fact]
        public void SourceWorkflows_AllSubscribeToProcessingFailures()
        {
            var id = Guid.NewGuid();
            var intentId = Guid.NewGuid();
            var slips = new[]
            {
                new CreateTrackRoutingSlipBuilder().Build(new CreateTrackResourcesEvent(
                    id, intentId, Guid.NewGuid(), "bucket", "picture", "final-picture", "audio", "final-audio",
                    "processed", _small, _medium, _large), correlationId: null).Build(),
                new AlbumPictureSourceRoutingSlipBuilder().Build(new CreateAlbumResourcesEvent(
                    id, intentId, "bucket", "picture", "final-picture", _small, _medium, _large), correlationId: null).Build(),
                new PlayListPictureSourceRoutingSlipBuilder().Build(new CreatePlayListResourcesEvent(
                    id, intentId, "bucket", "picture", "final-picture", _small, _medium, _large), correlationId: null).Build(),
                new TrackPictureSourceRoutingSlipBuilder().Build(new ChangeTrackPictureSourceEvent(
                    id, intentId, "bucket", "picture", "final-picture", _small, _medium, _large), correlationId: null).Build()
            };

            var expectedKinds = new[] { "TrackSource", "AlbumPicture", "PlayListPicture", "TrackPicture" };
            for (var index = 0; index < slips.Length; index++)
            {
                var slip = slips[index];
                Assert.Equal(expectedKinds[index], slip.Variables[RoutingSlipVariableNames.Workflow.ProcessKind]);
                Assert.Equal(id, slip.Variables[RoutingSlipVariableNames.Workflow.SubjectId]);
                Assert.False(slip.Variables.ContainsKey(RoutingSlipVariableNames.Workflow.CorrelationId));
                Assert.Contains(slip.Subscriptions, subscription =>
                    subscription.Address == new Uri($"queue:{ProcessingSlipFaultConsumer.QueueName}")
                    && subscription.Events == (RoutingSlipEvents.Faulted | RoutingSlipEvents.CompensationFailed));
            }
        }

        [Fact]
        public void PictureAndAudioWorkflows_PreserveExistingKindStringsAndCorrelation()
        {
            var id = Guid.NewGuid();
            var correlationId = Guid.NewGuid();
            var configuration = new WorkerConfiguration();
            var pictures = new PictureWorkflowRoutingSlipBuilder(configuration);

            var slips = new[]
            {
                pictures.Build(new ChangeTrackPictureEvent(id, "bucket", "source", _small, _medium, _large), correlationId).Build(),
                pictures.Build(new ChangeAlbumPictureEvent(id, "bucket", "source", _small, _medium, _large), correlationId).Build(),
                pictures.Build(new ChangePlayListPictureEvent(id, "bucket", "source", _small, _medium, _large), correlationId).Build(),
                new AudioWorkflowRoutingSlipBuilder(configuration).Build(
                    new ChangeTrackAudioEvent(id, "bucket", "source", "bucket", "processed"), correlationId).Build()
            };

            var kinds = new[] { "TrackPicture", "AlbumPicture", "PlayListPicture", "TrackAudio" };
            for (var index = 0; index < slips.Length; index++)
            {
                Assert.Equal(kinds[index], slips[index].Variables[RoutingSlipVariableNames.Workflow.ProcessKind]);
                Assert.Equal(correlationId, slips[index].Variables[RoutingSlipVariableNames.Workflow.CorrelationId]);
            }
        }

        [Fact]
        public void RemoveFileArguments_OldMessagesRemainSingleObjectDeletes()
        {
            var arguments = JsonSerializer.Deserialize<RemoveFileFromBucketArguments>("""
                { "Bucket": "bucket", "Key": "original" }
                """);

            Assert.NotNull(arguments);
            Assert.False(arguments.IsFolder);

            var folderArguments = new RemoveFileFromBucketArguments("bucket", "processed", IsFolder: true);
            var roundTrip = JsonSerializer.Deserialize<RemoveFileFromBucketArguments>(JsonSerializer.Serialize(folderArguments));
            Assert.Equal(folderArguments, roundTrip);
        }

        [Fact]
        public async Task TrackDeletion_DeletesTheProcessedFolder()
        {
            await using var database = await TestDatabase.CreateAsync();
            var user = TestEntities.User();
            var track = TestEntities.Track(user);
            database.Users.Add(user);
            database.Tracks.Add(track);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var slip = (await new DeleteTrackRoutingSlipBuilder(database, new TrackConfiguration(),
                    new ApplicationStorageConfiguration { Bucket = "bucket" })
                .BuildAsync(track.Id, user.Id, correlationId: null, TestContext.Current.CancellationToken)).Build();
            var removal = Assert.Single(slip.Itinerary, activity => activity.Name == ActivityNames.RemoveTrackProcessedAudio);
            var arguments = JsonSerializer.Deserialize<RemoveFileFromBucketArguments>(JsonSerializer.Serialize(removal.Arguments),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            Assert.NotNull(arguments);
            Assert.True(arguments.IsFolder);
        }

        [Fact]
        public async Task PlayListDeletion_PreservesChecksForNullableLegacyDatabaseColumns()
        {
            await using var database = await TestDatabase.CreateAsync();
            var user = TestEntities.User();
            var playList = TestEntities.PlayList(user.Id);
            database.Users.Add(user);
            database.PlayLists.Add(playList);
            Assert.NotNull(playList.Pictures);
            database.Entry(playList.Pictures).Property(nameof(CoverPictures.SmallName)).CurrentValue = null;
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            var slip = (await new DeletePlayListRoutingSlipBuilder(database, new PlayListConfiguration(),
                    new ApplicationStorageConfiguration { Bucket = "bucket" })
                .BuildAsync(playList.Id, user.Id, correlationId: null, TestContext.Current.CancellationToken)).Build();

            Assert.DoesNotContain(slip.Itinerary, activity => activity.Name == ActivityNames.RemovePlayListSmallPicture);
            Assert.Contains(slip.Itinerary, activity => activity.Name == ActivityNames.RemovePlayListMediumPicture);
        }
    }
}
