using Musify.Application.Albums;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.Albums
{
    public sealed class GetAlbumCoverQueryHandlerTests : HandlerTestBase
    {
        GetAlbumCoverQueryHandler CreateHandler() =>
            new(Database, new CoverLocator(TestConfigurations.Storage("covers-bucket")), TestConfigurations.Album());

        [Theory]
        [InlineData(PictureSize.Small, "small.webp")]
        [InlineData(PictureSize.Large, "large.webp")]
        [InlineData(PictureSize.Medium, "medium.webp")]
        public async Task Handle_ExistingAlbum_ReturnsRequestedSize(PictureSize size, string expectedFileName)
        {
            var owner = TestEntities.User();
            var album = TestEntities.Album(owner.Id);
            await SeedAsync(owner, album);

            var result = await CreateHandler().Handle(new GetAlbumCoverQuery(album.Id, size), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("covers-bucket", result.AssertSuccess<CoverLocation>().Bucket);
            Assert.EndsWith(expectedFileName, result.AssertSuccess<CoverLocation>().Key);
        }

        [Fact]
        public async Task Handle_AlbumMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetAlbumCoverQuery(Guid.NewGuid(), PictureSize.Small), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
