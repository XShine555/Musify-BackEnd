using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Tests.TestSupport;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class CreateAlbumCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        CreateAlbumCommandHandler CreateHandler() => new CreateAlbumCommandHandler(
            _eventBus,
            Database,
            new UploadIntentValidator(Database, _storageService, TestClock.Create()),
            NoOpLogger<CreateAlbumCommandHandler>(),
            TestConfigurations.Storage(),
            TestConfigurations.Album(),
            TestConfigurations.UploadIntent());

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

            Assert.False(result.IsError);
            Assert.Equal("My Album", result.Value.Title);
            Assert.Equal("A description", result.Value.Description);
            Assert.Equal(2024, result.Value.ReleaseYear);
            Assert.Equal(owner.Id, result.Value.OwnerUserId);
            Assert.Equal(0, result.Value.TrackCount);

            var stored = await Database.Albums.FindAsync([result.Value.Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal("MY ALBUM", stored.NormalizedTitle);
            Assert.Equal("cover.webp", stored.Pictures?.OriginalName);
            await _eventBus.Received(1).PublishAsync(Arg.Any<Musify.Application.Events.CreateAlbumResourcesEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_UserDoesNotExist_ReturnsNotFound()
        {
            var command = new CreateAlbumCommand(404, "Orphan Album", null, null, Guid.NewGuid());

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        }

        [Fact]
        public async Task Handle_PictureIntentNotFound_ReturnsError()
        {
            var owner = TestEntities.User();
            await SeedAsync(owner);

            var command = new CreateAlbumCommand(owner.Id, "My Album", null, null, Guid.NewGuid());

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.True(result.IsError);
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

            Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
            Assert.False(await Database.Albums.AnyAsync(TestContext.Current.CancellationToken));
        }
    }
}
