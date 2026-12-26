using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Application.Tracks.Services;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class ChangeTrackImageCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        ChangeTrackImageCommandHandler CreateHandler() => new ChangeTrackImageCommandHandler(
            Database,
            new TrackAccess(Database),
            TestPictureServices.CreateTrack(Database, _eventBus, _storageService),
            NoOpLogger<ChangeTrackImageCommandHandler>());

        void StorageContainsUploadedObject() =>
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));

        [Fact]
        public async Task Handle_ValidPictureIntent_PublishesPictureWorkflowEvent()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, "Unchanged Title");
            var intent = TestEntities.UploadIntent(owner.Id, objectName: "new-cover.webp");
            await SeedAsync(owner, track, intent);

            var result = await CreateHandler().Handle(
                new ChangeTrackImageCommand(owner.Id, track.Id, intent.Id),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("Unchanged Title", result.AssertSuccess<TrackApplicationResponse>().Title);
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<ChangeTrackPictureSourceEvent>(message =>
                    message.TrackId == track.Id
                    && message.PictureIntentId == intent.Id
                    && message.PictureSourceKey == intent.Key
                    && message.PictureDestinationKey.EndsWith("new-cover.webp", StringComparison.Ordinal)),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_PictureIntentForAnotherPurpose_ReturnsValidationError()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            var intent = TestEntities.UploadIntent(owner.Id, UploadIntentPurpose.PlayListPicture);
            await SeedAsync(owner, track, intent);

            var result = await CreateHandler().Handle(
                new ChangeTrackImageCommand(owner.Id, track.Id, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
            await _eventBus.DidNotReceive().PublishAsync(
                Arg.Any<ChangeTrackPictureSourceEvent>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_UnknownPictureIntent_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new ChangeTrackImageCommand(owner.Id, track.Id, Guid.NewGuid()),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
            await _eventBus.DidNotReceive().PublishAsync(
                Arg.Any<ChangeTrackPictureSourceEvent>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(
                new ChangeTrackImageCommand(1, Guid.NewGuid(), Guid.NewGuid()),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndKeepsTheUpload()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var track = TestEntities.Track(owner);
            var intent = TestEntities.UploadIntent(stranger.Id);
            await SeedAsync(owner, stranger, track, intent);

            var result = await CreateHandler().Handle(
                new ChangeTrackImageCommand(stranger.Id, track.Id, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            var storedIntent = await StoredData.UploadIntents.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(UploadIntentStatus.Issued, storedIntent.Status);
            await _eventBus.DidNotReceive().PublishAsync(
                Arg.Any<ChangeTrackPictureSourceEvent>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_IntentConsumedConcurrently_ReturnsConflict()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, "Unchanged Title");
            var intent = TestEntities.UploadIntent(owner.Id, objectName: "new-cover.webp");
            await SeedAsync(owner, track, intent);
            ConcurrentIntentChange.ChangeStatusOnPublish<ChangeTrackPictureSourceEvent>(_eventBus, Database, UploadIntentStatus.Consumed);

            var result = await CreateHandler().Handle(
                new ChangeTrackImageCommand(owner.Id, track.Id, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.Equal(UploadIntentValidator.AlreadyConsumedMessage, result.AssertError<IAppError>().Description);
        }
    }
}
