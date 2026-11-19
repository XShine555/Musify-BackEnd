using ErrorOr;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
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
            _eventBus,
            new UploadIntentValidator(Database, _storageService, TestClock.Create()),
            NoOpLogger<ChangeTrackImageCommandHandler>(),
            TestConfigurations.Storage(),
            TestConfigurations.Track(),
            TestConfigurations.UploadIntent());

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

            Assert.False(result.IsError, string.Join("; ", result.Errors.Select(error => error.Description)));
            Assert.Equal("Unchanged Title", result.Value.Title);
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

            Assert.Equal(ErrorType.Validation, result.FirstError.Type);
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

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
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

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbidden()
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

            Assert.Equal(ErrorType.Forbidden, result.FirstError.Type);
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

            Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
            Assert.Equal(UploadIntentValidator.AlreadyConsumedMessage, result.FirstError.Description);
        }
    }
}
