using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class ChangeAlbumImageCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        ChangeAlbumImageCommandHandler CreateHandler() => new ChangeAlbumImageCommandHandler(
            Database,
            TestPictureServices.CreateAlbum(Database, _eventBus, _storageService),
            NoOpLogger<ChangeAlbumImageCommandHandler>());

        void StorageContainsUploadedObject() =>
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));

        [Fact]
        public async Task Handle_ValidPictureIntent_KeepsCurrentPictureAndPublishesSourceEvent()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id, title: "Old Title");
            var intent = TestEntities.UploadIntent(owner.Id, UploadIntentPurpose.AlbumPicture, objectName: "new-cover.webp");
            var currentPictureName = album.Pictures?.OriginalName;
            await SeedAsync(owner, album, intent);

            var command = new ChangeAlbumImageCommand(owner.Id, album.Id, intent.Id);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("Old Title", result.AssertSuccess<AlbumApplicationResponse>().Title);
            var stored = await Database.Albums.FindAsync([album.Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.NotNull(currentPictureName);
            Assert.Equal(currentPictureName, stored.Pictures?.OriginalName);
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<ChangeAlbumPictureSourceEvent>(message =>
                    message.AlbumId == album.Id
                    && message.PictureIntentId == intent.Id
                    && message.PictureSourceKey == intent.Key
                    && message.PictureDestinationKey.EndsWith("new-cover.webp")),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_AlbumMissing_ReturnsNotFound()
        {
            var command = new ChangeAlbumImageCommand(1, Guid.NewGuid(), Guid.NewGuid());

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<ChangeAlbumPictureSourceEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndKeepsTheUpload()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var album = TestEntities.Album(owner.Id);
            var intent = TestEntities.UploadIntent(stranger.Id, UploadIntentPurpose.AlbumPicture);
            await SeedAsync(owner, stranger, album, intent);

            var command = new ChangeAlbumImageCommand(stranger.Id, album.Id, intent.Id);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            var storedIntent = await StoredData.UploadIntents.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(UploadIntentStatus.Issued, storedIntent.Status);
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<ChangeAlbumPictureSourceEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_UnknownPictureIntent_ReturnsNotFoundWithoutChangingPicture()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            var originalPictureName = album.Pictures?.OriginalName;
            await SeedAsync(owner, album);

            var command = new ChangeAlbumImageCommand(owner.Id, album.Id, Guid.NewGuid());

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
            var stored = await Database.Albums.FindAsync([album.Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal(originalPictureName, stored.Pictures?.OriginalName);
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<ChangeAlbumPictureSourceEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_IntentConsumedConcurrently_ReturnsConflict()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id, title: "Old Title");
            var intent = TestEntities.UploadIntent(owner.Id, UploadIntentPurpose.AlbumPicture, objectName: "new-cover.webp");
            await SeedAsync(owner, album, intent);
            ConcurrentIntentChange.ChangeStatusOnPublish<ChangeAlbumPictureSourceEvent>(_eventBus, Database, UploadIntentStatus.Consumed);

            var result = await CreateHandler().Handle(
                new ChangeAlbumImageCommand(owner.Id, album.Id, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.Equal(UploadIntentValidator.AlreadyConsumedMessage, result.AssertError<IAppError>().Description);
        }
    }
}
