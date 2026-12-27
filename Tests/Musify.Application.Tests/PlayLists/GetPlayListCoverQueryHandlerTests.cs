using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Services;
using Musify.Application.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class GetPlayListCoverQueryHandlerTests : HandlerTestBase
    {
        GetPlayListCoverQueryHandler CreateHandler() =>
            new(Database, new PlayListAccess(Database), new CoverLocator(TestConfigurations.Storage("covers-bucket")), TestConfigurations.PlayList());

        [Theory]
        [InlineData(PictureSize.Small, "small.webp")]
        [InlineData(PictureSize.Large, "large.webp")]
        [InlineData(PictureSize.Medium, "medium.webp")]
        public async Task Handle_ExistingPlayList_ReturnsRequestedSize(PictureSize size, string expectedFileName)
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(playList.Id, size, owner.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("covers-bucket", result.AssertSuccess<CoverLocation>().Bucket);
            Assert.EndsWith(expectedFileName, result.AssertSuccess<CoverLocation>().Key);
        }

        [Fact]
        public async Task Handle_PrivatePlayListRequestedByStranger_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Private);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(playList.Id, PictureSize.Small, RequestingUserId: null), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_PublicPlayListRequestedAnonymously_ReturnsPublicLocation()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Public);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(playList.Id, PictureSize.Small, RequestingUserId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.True(result.AssertSuccess<CoverLocation>().IsPublic);
        }

        [Fact]
        public async Task Handle_RemovingPlayList_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, lifeCycleStatus: LifeCycleStatus.Removing, visibility: PlaylistVisibility.Public);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(playList.Id, PictureSize.Small, owner.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_PlayListMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(Guid.NewGuid(), PictureSize.Small, RequestingUserId: null), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_PlayListWithoutPictures_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            playList.Pictures = null;
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(playList.Id, PictureSize.Small, owner.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
