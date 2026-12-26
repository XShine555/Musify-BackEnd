using Microsoft.EntityFrameworkCore;
using Musify.Application.Albums;
using Musify.Application.Albums.Responses;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class ChangeAlbumCommandHandlerTests : HandlerTestBase
    {
        ChangeAlbumCommandHandler CreateHandler() => new ChangeAlbumCommandHandler(
            Database,
            NoOpLogger<ChangeAlbumCommandHandler>());

        [Fact]
        public async Task Handle_Owner_ReplacesTitleDescriptionAndReleaseYear()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id, title: "Old Title", description: "Old", releaseYear: 2020);
            await SeedAsync(owner, album);

            var command = new ChangeAlbumCommand(owner.Id, album.Id, "  New Title  ", "New description", 2025);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("New Title", result.AssertSuccess<AlbumApplicationResponse>().Title);
            Assert.Equal("New description", result.AssertSuccess<AlbumApplicationResponse>().Description);
            Assert.Equal(2025, result.AssertSuccess<AlbumApplicationResponse>().ReleaseYear);

            var stored = await StoredData.Albums.SingleAsync(item => item.Id == album.Id, TestContext.Current.CancellationToken);
            Assert.Equal("NEW TITLE", stored.NormalizedTitle);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Handle_EmptyDescription_ClearsStoredDescription(string? description)
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id, description: "Original description");
            await SeedAsync(owner, album);

            var command = new ChangeAlbumCommand(owner.Id, album.Id, "Title", description, 2024);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Null(result.AssertSuccess<AlbumApplicationResponse>().Description);
            var stored = await StoredData.Albums.SingleAsync(item => item.Id == album.Id, TestContext.Current.CancellationToken);
            Assert.Null(stored.Description);
        }

        [Fact]
        public async Task Handle_NullReleaseYear_ClearsStoredReleaseYear()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id, releaseYear: 2020);
            await SeedAsync(owner, album);

            var command = new ChangeAlbumCommand(owner.Id, album.Id, "Title", "Description", null);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Null(result.AssertSuccess<AlbumApplicationResponse>().ReleaseYear);
            var stored = await StoredData.Albums.SingleAsync(item => item.Id == album.Id, TestContext.Current.CancellationToken);
            Assert.Null(stored.ReleaseYear);
        }

        [Fact]
        public async Task Handle_Owner_LeavesPicturesUnchanged()
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            var originalPictureName = album.Pictures?.OriginalName;
            await SeedAsync(owner, album);

            var command = new ChangeAlbumCommand(owner.Id, album.Id, "Renamed", null, null);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var stored = await StoredData.Albums.SingleAsync(item => item.Id == album.Id, TestContext.Current.CancellationToken);
            Assert.Equal(originalPictureName, stored.Pictures?.OriginalName);
        }

        [Fact]
        public async Task Handle_AlbumMissing_ReturnsNotFound()
        {
            var command = new ChangeAlbumCommand(1, Guid.NewGuid(), "Title", null, null);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_NotOwner_ReturnsForbiddenAndKeepsTheAlbum()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var album = TestEntities.Album(owner.Id, title: "Original", description: "Description", releaseYear: 2020);
            await SeedAsync(owner, stranger, album);

            var command = new ChangeAlbumCommand(stranger.Id, album.Id, "Hijacked", null, null);

            var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
            var stored = await StoredData.Albums.SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal("Original", stored.Title);
            Assert.Equal("Description", stored.Description);
            Assert.Equal(2020, stored.ReleaseYear);
        }
    }
}
