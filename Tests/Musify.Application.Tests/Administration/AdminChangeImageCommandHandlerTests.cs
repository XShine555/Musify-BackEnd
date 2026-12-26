using Microsoft.EntityFrameworkCore;
using Musify.Application.Administration;
using Musify.Application.Administration.Services;
using Musify.Application.Contracts;
using Musify.Application.Events;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Administration
{
    public sealed class AdminChangeImageCommandHandlerTests : HandlerTestBase
    {
        const long OwnerId = 1;

        const long AdministratorId = 2;

        const string PictureName = "admin-cover.webp";

        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        public AdminChangeImageCommandHandlerTests() =>
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));

        AdminActivityRecorder ActivityRecorder => new AdminActivityRecorder(Database, TestClock.Create());

        AdminChangeTrackImageCommandHandler CreateTrackHandler() => new AdminChangeTrackImageCommandHandler(
            Database,
            TestPictureServices.CreateTrack(Database, _eventBus, _storageService),
            ActivityRecorder,
            NoOpLogger<AdminChangeTrackImageCommandHandler>());

        AdminChangePlayListImageCommandHandler CreatePlayListHandler() => new AdminChangePlayListImageCommandHandler(
            Database,
            TestPictureServices.CreatePlayList(Database, _eventBus, _storageService),
            ActivityRecorder,
            NoOpLogger<AdminChangePlayListImageCommandHandler>());

        AdminChangeAlbumImageCommandHandler CreateAlbumHandler() => new AdminChangeAlbumImageCommandHandler(
            Database,
            TestPictureServices.CreateAlbum(Database, _eventBus, _storageService),
            ActivityRecorder,
            NoOpLogger<AdminChangeAlbumImageCommandHandler>());

        async Task AssertActivityAsync(AdminResourceKind kind, Guid resourceId)
        {
            var activity = await Database.AdminActivities.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(AdministratorId, activity.ActorUserId);
            Assert.Equal(kind, activity.ResourceKind);
            Assert.Equal(resourceId, activity.ResourceId);
            Assert.Equal(AdminChange.Updated, activity.Change);
        }

        [Fact]
        public async Task ChangeTrackImage_PublishesThePictureUnderTheOwnerAndRecordsTheActivity()
        {
            var owner = TestEntities.User(OwnerId, "owner");
            var track = TestEntities.Track(owner);
            var intent = TestEntities.UploadIntent(AdministratorId, objectName: PictureName);
            await SeedAsync(owner, TestEntities.User(AdministratorId, "administrator"), track, intent);

            var result = await CreateTrackHandler().Handle(
                new AdminChangeTrackImageCommand(AdministratorId, track.Id, intent.Id, "Wrong cover"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var ownerPath = TestConfigurations.Track().Routes.BuildOriginalPicturePath(OwnerId, PictureName);
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<ChangeTrackPictureSourceEvent>(message =>
                    message.TrackId == track.Id && message.PictureDestinationKey == ownerPath),
                Arg.Any<CancellationToken>());
            await AssertActivityAsync(AdminResourceKind.Track, track.Id);
        }

        [Fact]
        public async Task ChangePlayListImage_PublishesThePictureUnderTheOwnerAndRecordsTheActivity()
        {
            var playList = TestEntities.PlayList(OwnerId);
            var currentPictureName = playList.Pictures?.SmallName;
            var intent = TestEntities.UploadIntent(
                AdministratorId, UploadIntentPurpose.PlayListPicture, objectName: PictureName);
            await SeedAsync(
                TestEntities.User(OwnerId, "owner"),
                TestEntities.User(AdministratorId, "administrator"),
                playList,
                intent);

            var result = await CreatePlayListHandler().Handle(
                new AdminChangePlayListImageCommand(AdministratorId, playList.Id, intent.Id, "Wrong cover"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var ownerPath = TestConfigurations.PlayList().Routes.BuildOriginalPicturePath(OwnerId, PictureName);
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<ChangePlayListPictureSourceEvent>(message => message.PictureDestinationKey == ownerPath),
                Arg.Any<CancellationToken>());
            Assert.Equal(currentPictureName, playList.Pictures?.SmallName);
            await AssertActivityAsync(AdminResourceKind.PlayList, playList.Id);
        }

        [Fact]
        public async Task ChangeAlbumImage_PublishesThePictureUnderTheOwnerAndRecordsTheActivity()
        {
            var album = TestEntities.Album(OwnerId);
            var currentPictureName = album.Pictures?.SmallName;
            var intent = TestEntities.UploadIntent(
                AdministratorId, UploadIntentPurpose.AlbumPicture, objectName: PictureName);
            await SeedAsync(
                TestEntities.User(OwnerId, "owner"),
                TestEntities.User(AdministratorId, "administrator"),
                album,
                intent);

            var result = await CreateAlbumHandler().Handle(
                new AdminChangeAlbumImageCommand(AdministratorId, album.Id, intent.Id, "Wrong cover"),
                TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var ownerPath = TestConfigurations.Album().Routes.BuildOriginalPicturePath(OwnerId, PictureName);
            await _eventBus.Received(1).PublishAsync(
                Arg.Is<ChangeAlbumPictureSourceEvent>(message => message.PictureDestinationKey == ownerPath),
                Arg.Any<CancellationToken>());
            Assert.Equal(currentPictureName, album.Pictures?.SmallName);
            await AssertActivityAsync(AdminResourceKind.Album, album.Id);
        }

        [Fact]
        public async Task ChangeTrackImage_UploadOfAnotherUser_ChangesNothing()
        {
            var owner = TestEntities.User(OwnerId, "owner");
            var track = TestEntities.Track(owner);
            var intent = TestEntities.UploadIntent(OwnerId, objectName: PictureName);
            await SeedAsync(owner, TestEntities.User(AdministratorId, "administrator"), track, intent);

            var result = await CreateTrackHandler().Handle(
                new AdminChangeTrackImageCommand(AdministratorId, track.Id, intent.Id, "Wrong cover"),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
            await _eventBus.DidNotReceive().PublishAsync(
                Arg.Any<ChangeTrackPictureSourceEvent>(),
                Arg.Any<CancellationToken>());
            Assert.False(await Database.AdminActivities.AnyAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ChangeTrackImage_WithoutReason_ReturnsValidationFailed()
        {
            var result = await CreateTrackHandler().Handle(
                new AdminChangeTrackImageCommand(AdministratorId, Guid.NewGuid(), Guid.NewGuid(), " "),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
        }
    }
}
