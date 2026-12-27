using Microsoft.EntityFrameworkCore;
using Musify.Application.Contracts;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class CreatePlayListCommandHandlerTests : HandlerTestBase
    {
        readonly IEventBus _eventBus = Substitute.For<IEventBus>();

        readonly IStorageService _storageService = Substitute.For<IStorageService>();

        CreatePlayListCommandHandler CreateHandler() => new CreatePlayListCommandHandler(
            Database,
            TestPictureServices.CreateStarter(Database, _eventBus, _storageService),
            NoOpLogger<CreatePlayListCommandHandler>(),
            TestConfigurations.Storage(),
            TestConfigurations.PlayList());

        [Fact]
        public async Task Handle_NoPictureIntent_CreatesPlayListWithoutPictures()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new CreatePlayListCommand(user.Id, "My Playlist", "A description", PictureIntentId: null, PlaylistVisibility.Private);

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
            var intent = TestEntities.UploadIntent(user.Id, UploadIntentPurpose.PlayListPicture, objectName: "cover.webp");
            await SeedAsync(user, intent);

            var command = new CreatePlayListCommand(user.Id, "My Playlist", null, intent.Id, PlaylistVisibility.Private);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await Database.PlayLists.FindAsync([result.AssertSuccess<PlayListApplicationResponse>().Id], TestContext.Current.CancellationToken);
            Assert.NotNull(stored);
            Assert.Equal("cover.webp", stored.Pictures?.OriginalName);
            Assert.Equal($"uploads/{user.Id}/PlayLists/OriginalPictures/cover.webp", stored.Pictures?.OriginalKey);
            await _eventBus.Received(1).PublishAsync(Arg.Any<Musify.Application.Events.CreatePlayListResourcesEvent>(), Arg.Any<CancellationToken>());
        }

        [Theory]
        [InlineData(PlaylistVisibility.Private)]
        [InlineData(PlaylistVisibility.Public)]
        public async Task Handle_StoresTheVisibility(PlaylistVisibility visibility)
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new CreatePlayListCommand(user.Id, "My Playlist", null, PictureIntentId: null, visibility);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.Equal(visibility, result.AssertSuccess<PlayListApplicationResponse>().Visibility);
            var stored = await StoredData.PlayLists.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(visibility, stored.Visibility);
        }

        [Theory]
        [InlineData("  Some words  ", "Some words")]
        [InlineData("   ", null)]
        public async Task Handle_StoresTheDetailsCleanedAsAChangeDoes(string description, string? storedDescription)
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new CreatePlayListCommand(
                user.Id,
                "  My Playlist  ",
                description,
                PictureIntentId: null,
                PlaylistVisibility.Private);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.Equal("My Playlist", result.AssertSuccess<PlayListApplicationResponse>().Name);
            var stored = await StoredData.PlayLists.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("My Playlist", stored.Name);
            Assert.Equal("MY PLAYLIST", stored.NormalizedName);
            Assert.Equal(storedDescription, stored.Description);
        }

        [Fact]
        public async Task Handle_UserMissing_ReturnsNotFound()
        {
            var command = new CreatePlayListCommand(404, "Orphan Playlist", null, null, PlaylistVisibility.Private);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_PictureIntentNotFound_ReturnsError()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var command = new CreatePlayListCommand(user.Id, "My Playlist", null, Guid.NewGuid(), PlaylistVisibility.Private);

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
            var intent = TestEntities.UploadIntent(user.Id, UploadIntentPurpose.PlayListPicture, objectName: "cover.webp");
            await SeedAsync(user, intent);
            ConcurrentIntentChange.ChangeStatusOnPublish<Musify.Application.Events.CreatePlayListResourcesEvent>(_eventBus, Database, UploadIntentStatus.Consumed);

            var result = await CreateHandler().Handle(
                new CreatePlayListCommand(user.Id, "My Playlist", null, intent.Id, PlaylistVisibility.Private),
                TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
            Assert.False(await Database.PlayLists.AnyAsync(TestContext.Current.CancellationToken));
        }
    }
}
