using Microsoft.EntityFrameworkCore;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class ChangePlayListCommandHandlerTests : HandlerTestBase
    {
        ChangePlayListCommandHandler CreateHandler() => new ChangePlayListCommandHandler(
            Database,
            new PlayListAccess(Database),
            NoOpLogger<ChangePlayListCommandHandler>());

        [Fact]
        public async Task Handle_Owner_ReplacesNameDescriptionAndVisibility()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, "Old Name", "Old description", visibility: PlaylistVisibility.Private);
            await SeedAsync(owner, playList);

            var command = new ChangePlayListCommand(owner.Id, playList.Id, "  New Name  ", "  New description  ", PlaylistVisibility.Public);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("New Name", result.AssertSuccess<PlayListApplicationResponse>().Name);
            Assert.Equal("New description", result.AssertSuccess<PlayListApplicationResponse>().Description);
            Assert.Equal(PlaylistVisibility.Public, result.AssertSuccess<PlayListApplicationResponse>().Visibility);

            var stored = await StoredData.PlayLists.SingleAsync(item => item.Id == playList.Id, TestContext.Current.CancellationToken);
            Assert.Equal("NEW NAME", stored.NormalizedName);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Handle_EmptyDescription_ClearsStoredDescription(string? description)
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, "Name", "Original description");
            await SeedAsync(owner, playList);

            var command = new ChangePlayListCommand(owner.Id, playList.Id, "Name", description, PlaylistVisibility.Private);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Null(result.AssertSuccess<PlayListApplicationResponse>().Description);
            var stored = await StoredData.PlayLists.SingleAsync(item => item.Id == playList.Id, TestContext.Current.CancellationToken);
            Assert.Null(stored.Description);
        }

        [Fact]
        public async Task Handle_VisibilityPrivate_ReplacesPublicVisibility()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Public);
            await SeedAsync(owner, playList);

            var command = new ChangePlayListCommand(owner.Id, playList.Id, "Name", null, PlaylistVisibility.Private);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(PlaylistVisibility.Private, result.AssertSuccess<PlayListApplicationResponse>().Visibility);
        }

        [Fact]
        public async Task Handle_Owner_LeavesPicturesUnchanged()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var originalPictureName = playList.Pictures?.OriginalName;
            await SeedAsync(owner, playList);

            var command = new ChangePlayListCommand(owner.Id, playList.Id, "Renamed", null, PlaylistVisibility.Private);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.PlayLists.SingleAsync(item => item.Id == playList.Id, TestContext.Current.CancellationToken);
            Assert.Equal(originalPictureName, stored.Pictures?.OriginalName);
        }

        [Fact]
        public async Task Handle_PlayListMissing_ReturnsNotFound()
        {
            var command = new ChangePlayListCommand(1, Guid.NewGuid(), "New Name", null, PlaylistVisibility.Private);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndKeepsThePlayList()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var playList = TestEntities.PlayList(owner.Id, "Original", "Description", visibility: PlaylistVisibility.Public);
            await SeedAsync(owner, stranger, playList);

            var command = new ChangePlayListCommand(stranger.Id, playList.Id, "Hijacked", null, PlaylistVisibility.Private);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            var stored = await StoredData.PlayLists.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Original", stored.Name);
            Assert.Equal("Description", stored.Description);
            Assert.Equal(PlaylistVisibility.Public, stored.Visibility);
        }
    }
}
