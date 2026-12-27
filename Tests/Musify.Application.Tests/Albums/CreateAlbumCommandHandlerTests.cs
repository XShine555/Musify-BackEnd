using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums;
using Musify.Application.Albums.Responses;
using Musify.Application.Contracts;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class CreateAlbumCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        CreateAlbumCommandHandler CreateHandler() => new CreateAlbumCommandHandler(
            Database,
            TestPictureServices.CreateStarter(Database, _eventBus, _storageService),
            NoOpLogger<CreateAlbumCommandHandler>(),
            TestConfigurations.Storage(),
            TestConfigurations.Album());

        [Fact]
        public async Task Handle_ValidPictureIntent_CreatesAlbumAndPublishesResourcesEvent()
        {
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));

            var owner = TestEntities.User();
            var intent = TestEntities.UploadIntent(owner.Id, Musify.Domain.ValueObjects.UploadIntentPurpose.AlbumPicture, objectName: "cover.webp");
            await SeedAsync(owner, intent);

            var command = new CreateAlbumCommand(owner.Id, "  My Album  ", "A description", 2024, intent.Id);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("My Album", result.AssertSuccess<AlbumApplicationResponse>().Title);
            Assert.Equal("A description", result.AssertSuccess<AlbumApplicationResponse>().Description);
            Assert.Equal(2024, result.AssertSuccess<AlbumApplicationResponse>().ReleaseYear);
            Assert.Equal(owner.Id, result.AssertSuccess<AlbumApplicationResponse>().OwnerUserId);
            Assert.Equal(0, result.AssertSuccess<AlbumApplicationResponse>().TrackCount);

            var stored = await Database.Albums.FindAsync([result.AssertSuccess<AlbumApplicationResponse>().Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal("MY ALBUM", stored.NormalizedTitle);
            Assert.Equal("cover.webp", stored.Pictures?.OriginalName);
            Assert.Equal($"uploads/{owner.Id}/Albums/OriginalPictures/cover.webp", stored.Pictures?.OriginalKey);
            await _eventBus.Received(1).PublishAsync(Arg.Any<Musify.Application.Events.CreateAlbumResourcesEvent>(), Arg.Any<CancellationToken>());
        }

        [Theory]
        [InlineData("  Some words  ", "Some words")]
        [InlineData("   ", null)]
        public async Task Handle_StoresTheDescriptionCleanedAsAChangeDoes(string description, string? storedDescription)
        {
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));
            var owner = TestEntities.User();
            var intent = TestEntities.UploadIntent(owner.Id, Musify.Domain.ValueObjects.UploadIntentPurpose.AlbumPicture);
            await SeedAsync(owner, intent);

            var result = await CreateHandler().Handle(
                new CreateAlbumCommand(owner.Id, "My Album", description, null, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.Equal(storedDescription, result.AssertSuccess<AlbumApplicationResponse>().Description);
            var stored = await StoredData.Albums.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(storedDescription, stored.Description);
        }

        [Fact]
        public async Task Handle_UserDoesNotExist_ReturnsNotFound()
        {
            var command = new CreateAlbumCommand(404, "Orphan Album", null, null, Guid.NewGuid());

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_PictureIntentNotFound_ReturnsError()
        {
            var owner = TestEntities.User();
            await SeedAsync(owner);

            var command = new CreateAlbumCommand(owner.Id, "My Album", null, null, Guid.NewGuid());

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertError<IAppError>();
        }

        [Fact]
        public async Task Handle_IntentConsumedConcurrently_ReturnsConflictAndPersistsNoAlbum()
        {
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));
            var owner = TestEntities.User();
            var intent = TestEntities.UploadIntent(owner.Id, Musify.Domain.ValueObjects.UploadIntentPurpose.AlbumPicture, objectName: "cover.webp");
            await SeedAsync(owner, intent);
            ConcurrentIntentChange.ChangeStatusOnPublish<Musify.Application.Events.CreateAlbumResourcesEvent>(_eventBus, Database, Musify.Domain.ValueObjects.UploadIntentStatus.Consumed);

            var result = await CreateHandler().Handle(
                new CreateAlbumCommand(owner.Id, "My Album", null, null, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.False(await Database.Albums.AnyAsync(TestContext.Current.CancellationToken));
        }
    }
}
