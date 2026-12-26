using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class CreatePlayListCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        CreatePlayListCommandHandler CreateHandler() => new CreatePlayListCommandHandler(
            _eventBus,
            Database,
            new UploadIntentValidator(Database, _storageService, TestClock.Create()),
            NoOpLogger<CreatePlayListCommandHandler>(),
            TestConfigurations.Storage(),
            TestConfigurations.PlayList(),
            TestConfigurations.UploadIntent());

        [Fact]
        public async Task Handle_NoPictureIntent_CreatesPlayListWithoutPictures()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new CreatePlayListCommand(user.Id, "My Playlist", "A description", PictureIntentId: null);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("My Playlist", result.AssertSuccess<PlayListApplicationResponse>().Name);
            Assert.Null(result.AssertSuccess<PlayListApplicationResponse>().SmallImageKeyName);
            await _eventBus.DidNotReceive().PublishAsync(Arg.Any<Musify.Application.Events.CreatePlayListResourcesEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_WithValidPictureIntent_PublishesResourcesEvent()
        {
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));

            var user = TestEntities.User();
            var intent = TestEntities.UploadIntent(user.Id, Musify.Domain.ValueObjects.UploadIntentPurpose.PlayListPicture, objectName: "cover.webp");
            await SeedAsync(user, intent);

            var command = new CreatePlayListCommand(user.Id, "My Playlist", null, intent.Id);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await Database.PlayLists.FindAsync([result.AssertSuccess<PlayListApplicationResponse>().Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal("cover.webp", stored.Pictures?.OriginalName);
            Assert.Equal($"uploads/{user.Id}/PlayLists/OriginalPictures/cover.webp", stored.Pictures?.OriginalKey);
            await _eventBus.Received(1).PublishAsync(Arg.Any<Musify.Application.Events.CreatePlayListResourcesEvent>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Handle_NoVisibilitySpecified_DefaultsToPrivate()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new CreatePlayListCommand(user.Id, "My Playlist", null, PictureIntentId: null);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(Musify.Domain.ValueObjects.PlaylistVisibility.Private, result.AssertSuccess<PlayListApplicationResponse>().Visibility);
        }

        [Fact]
        public async Task Handle_PublicVisibility_PersistsIt()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new CreatePlayListCommand(user.Id, "My Playlist", null, PictureIntentId: null, Visibility: Musify.Domain.ValueObjects.PlaylistVisibility.Public);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(Musify.Domain.ValueObjects.PlaylistVisibility.Public, result.AssertSuccess<PlayListApplicationResponse>().Visibility);
        }

        [Fact]
        public async Task Handle_UserMissing_ReturnsNotFound()
        {
            var command = new CreatePlayListCommand(404, "Orphan Playlist", null, null);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_PictureIntentNotFound_ReturnsError()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new CreatePlayListCommand(user.Id, "My Playlist", null, Guid.NewGuid());

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertError<IAppError>();
        }

        [Fact]
        public async Task Handle_IntentConsumedConcurrently_ReturnsConflictAndPersistsNoPlayList()
        {
            _storageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));
            var user = TestEntities.User();
            var intent = TestEntities.UploadIntent(user.Id, Musify.Domain.ValueObjects.UploadIntentPurpose.PlayListPicture, objectName: "cover.webp");
            await SeedAsync(user, intent);
            ConcurrentIntentChange.ChangeStatusOnPublish<Musify.Application.Events.CreatePlayListResourcesEvent>(_eventBus, Database, Musify.Domain.ValueObjects.UploadIntentStatus.Consumed);

            var result = await CreateHandler().Handle(
                new CreatePlayListCommand(user.Id, "My Playlist", null, intent.Id),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.False(await Database.PlayLists.AnyAsync(TestContext.Current.CancellationToken));
        }
    }
}
