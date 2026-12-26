using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class ChangePlayListImageCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        ChangePlayListImageCommandHandler CreateHandler() => new ChangePlayListImageCommandHandler(
            Database,
            new PlayListAccess(Database),
            TestPictureServices.CreatePlayList(Database, _eventBus, _storageService),
            NoOpLogger<ChangePlayListImageCommandHandler>());

        void StorageContainsUploadedObject() =>
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));

        [Fact]
        public async Task Handle_ValidPictureIntent_LeavesPictureUnsetAndPublishesSourceEvent()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            playList.Pictures = null;
            var intent = TestEntities.UploadIntent(owner.Id, UploadIntentPurpose.PlayListPicture, objectName: "new-cover.webp");
            await SeedAsync(owner, playList, intent);

            var command = new ChangePlayListImageCommand(owner.Id, playList.Id, intent.Id);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Null(result.AssertSuccess<PlayListApplicationResponse>().SmallImageKeyName);
            var stored = await Database.PlayLists.FindAsync([playList.Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Null(stored.Pictures);
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<ChangePlayListPictureSourceEvent>(message =>
                    message.PlayListId == playList.Id
                    && message.PictureIntentId == intent.Id
                    && message.PictureSourceKey == intent.Key
                    && message.PictureDestinationKey.EndsWith("new-cover.webp")),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_IntentConsumedConcurrently_ReturnsConflict()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var intent = TestEntities.UploadIntent(owner.Id, UploadIntentPurpose.PlayListPicture, objectName: "new-cover.webp");
            await SeedAsync(owner, playList, intent);
            ConcurrentIntentChange.ChangeStatusOnPublish<ChangePlayListPictureSourceEvent>(_eventBus, Database, UploadIntentStatus.Consumed);

            var result = await CreateHandler().Handle(
                new ChangePlayListImageCommand(owner.Id, playList.Id, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.Equal(UploadIntentValidator.AlreadyConsumedMessage, result.AssertError<IAppError>().Description);
        }

        [Fact]
        public async Task Handle_PlayListMissing_ReturnsNotFound()
        {
            var command = new ChangePlayListImageCommand(1, Guid.NewGuid(), Guid.NewGuid());

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<ChangePlayListPictureSourceEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndKeepsTheUpload()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var playList = TestEntities.PlayList(owner.Id);
            var intent = TestEntities.UploadIntent(stranger.Id, UploadIntentPurpose.PlayListPicture);
            await SeedAsync(owner, stranger, playList, intent);

            var command = new ChangePlayListImageCommand(stranger.Id, playList.Id, intent.Id);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            var storedIntent = await StoredData.UploadIntents.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(UploadIntentStatus.Issued, storedIntent.Status);
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<ChangePlayListPictureSourceEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_UnknownPictureIntent_ReturnsNotFoundWithoutChangingPicture()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var originalPictureName = playList.Pictures?.OriginalName;
            await SeedAsync(owner, playList);

            var command = new ChangePlayListImageCommand(owner.Id, playList.Id, Guid.NewGuid());

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
            var stored = await Database.PlayLists.FindAsync([playList.Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal(originalPictureName, stored.Pictures?.OriginalName);
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<ChangePlayListPictureSourceEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_PictureIntentOfAnotherUser_ReturnsNotFound()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var playList = TestEntities.PlayList(owner.Id);
            var intent = TestEntities.UploadIntent(stranger.Id, UploadIntentPurpose.PlayListPicture);
            await SeedAsync(owner, stranger, playList, intent);

            var command = new ChangePlayListImageCommand(owner.Id, playList.Id, intent.Id);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_IntentExpiredConcurrently_ReturnsValidationError()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var intent = TestEntities.UploadIntent(owner.Id, UploadIntentPurpose.PlayListPicture, objectName: "new-cover.webp");
            await SeedAsync(owner, playList, intent);
            ConcurrentIntentChange.ChangeStatusOnPublish<ChangePlayListPictureSourceEvent>(_eventBus, Database, UploadIntentStatus.Expired);

            var result = await CreateHandler().Handle(
                new ChangePlayListImageCommand(owner.Id, playList.Id, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
            Assert.Equal(UploadIntentValidator.ExpiredMessage, result.AssertError<IAppError>().Description);
        }

        [Fact]
        public async Task Handle_IntentDeletedConcurrently_ReturnsNotFound()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var intent = TestEntities.UploadIntent(owner.Id, UploadIntentPurpose.PlayListPicture, objectName: "new-cover.webp");
            await SeedAsync(owner, playList, intent);
            ConcurrentIntentChange.DeleteOnPublish<ChangePlayListPictureSourceEvent>(_eventBus, Database);

            var result = await CreateHandler().Handle(
                new ChangePlayListImageCommand(owner.Id, playList.Id, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
            Assert.Equal(UploadIntentValidator.NotFoundMessage, result.AssertError<IAppError>().Description);
        }

        [Fact]
        public async Task Handle_IntentChangedAndRestoredConcurrently_ReturnsConflictToRetry()
        {
            StorageContainsUploadedObject();
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var intent = TestEntities.UploadIntent(owner.Id, UploadIntentPurpose.PlayListPicture, objectName: "new-cover.webp");
            await SeedAsync(owner, playList, intent);
            ConcurrentIntentChange.ChangeStatusOnPublish<ChangePlayListPictureSourceEvent>(_eventBus, Database, UploadIntentStatus.Issued);

            var result = await CreateHandler().Handle(
                new ChangePlayListImageCommand(owner.Id, playList.Id, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.Equal(UploadIntentValidator.ChangedConcurrentlyMessage, result.AssertError<IAppError>().Description);
        }
    }
}
