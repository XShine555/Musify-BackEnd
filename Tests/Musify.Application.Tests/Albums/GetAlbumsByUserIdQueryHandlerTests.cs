using Musify.Application.Albums;
using Musify.Application.Albums.Responses;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class GetAlbumsByUserIdQueryHandlerTests : HandlerTestBase
    {
        GetAlbumsByUserIdQueryHandler CreateHandler() => new GetAlbumsByUserIdQueryHandler(Database);

        [Fact]
        public async Task Handle_UserWithAlbums_ReturnsOnlyTheirAlbums()
        {
            var owner = TestEntities.User(1, "owner");
            var other = TestEntities.User(2, "other");
            await SeedAsync(owner, other, TestEntities.Album(owner.Id, "Mine"), TestEntities.Album(other.Id, "Theirs"));

            var result = await CreateHandler().Handle(new GetAlbumsByUserIdQuery(owner.Id, PageNumber: 1, PageSize: 10), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var album = Assert.Single(result.AssertSuccess<PaginatedResponse<AlbumApplicationResponse>>().Items);
            Assert.Equal("Mine", album.Title);
        }

        [Fact]
        public async Task Handle_UserMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetAlbumsByUserIdQuery(404, PageNumber: 1, PageSize: 10), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
