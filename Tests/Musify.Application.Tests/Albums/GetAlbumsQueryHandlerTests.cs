using Musify.Application.Albums;
using Musify.Application.Albums.Responses;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class GetAlbumsQueryHandlerTests : HandlerTestBase
    {
        GetAlbumsQueryHandler CreateHandler() => new GetAlbumsQueryHandler(Database);

        [Fact]
        public async Task Handle_NoTitleFilter_ReturnsAllAlbumsPaged()
        {
            var owner = TestEntities.User();
            await SeedAsync(owner, TestEntities.Album(owner.Id, "Alpha"), TestEntities.Album(owner.Id, "Beta"));

            var result = await CreateHandler().Handle(new GetAlbumsQuery(Title: null, PageNumber: 1, PageSize: 10), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(2, result.AssertSuccess<AlbumsSearchResponse>().TotalItemCount);
            Assert.All(result.AssertSuccess<AlbumsSearchResponse>().Items, item => Assert.NotNull(item.Album));
        }

        [Fact]
        public async Task Handle_TitleFilter_ReturnsMatchingAlbumsOnly()
        {
            var owner = TestEntities.User();
            await SeedAsync(owner, TestEntities.Album(owner.Id, "Rock Classics"), TestEntities.Album(owner.Id, "Jazz Favorites"));

            var result = await CreateHandler().Handle(new GetAlbumsQuery(Title: "rock", PageNumber: 1, PageSize: 10), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var item = Assert.Single(result.AssertSuccess<AlbumsSearchResponse>().Items);
            Assert.Equal("Rock Classics", item.Album.Title);
        }

        [Fact]
        public async Task Handle_PageSizeSmallerThanTotal_ReportsHasNextPage()
        {
            var owner = TestEntities.User();
            await SeedAsync(owner, TestEntities.Album(owner.Id, "One"), TestEntities.Album(owner.Id, "Two"), TestEntities.Album(owner.Id, "Three"));

            var result = await CreateHandler().Handle(new GetAlbumsQuery(Title: null, PageNumber: 1, PageSize: 2), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(2, result.AssertSuccess<AlbumsSearchResponse>().Items.Count);
            Assert.True(result.AssertSuccess<AlbumsSearchResponse>().HasNextPage);
        }
    }
}
