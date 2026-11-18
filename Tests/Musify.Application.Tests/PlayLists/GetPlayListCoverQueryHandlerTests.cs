using ErrorOr;
using Musify.Application.PlayLists;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class GetPlayListCoverQueryHandlerTests : HandlerTestBase
    {
        GetPlayListCoverQueryHandler CreateHandler() =>
            new(Database, TestConfigurations.Storage("covers-bucket"), TestConfigurations.PlayList());

        [Theory]
        [InlineData(PictureSize.Small, "small.webp") ]
        [InlineData(PictureSize.Large, "large.webp") ]
        [InlineData(PictureSize.Medium, "medium.webp") ]
        public async Task Handle_ExistingPlayList_ReturnsRequestedSize(PictureSize size, string expectedFileName)
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(playList.Id, size, owner.Id), TestContext.Current.CancellationToken);

            Assert.False(result.IsError);
            Assert.Equal("covers-bucket", result.Value.Bucket);
            Assert.EndsWith(expectedFileName, result.Value.Key);
        }

        [Fact]
        public async Task Handle_PrivatePlayListRequestedByStranger_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Private);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(playList.Id, PictureSize.Small), TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        }

        [Fact]
        public async Task Handle_PublicPlayListRequestedAnonymously_ReturnsPublicLocation()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, visibility: PlaylistVisibility.Public);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(playList.Id, PictureSize.Small), TestContext.Current.CancellationToken);

            Assert.False(result.IsError);
            Assert.True(result.Value.IsPublic);
        }

        [Fact]
        public async Task Handle_RemovingPlayList_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id, lifeCycleStatus: LifeCycleStatus.Removing, visibility: PlaylistVisibility.Public);
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(playList.Id, PictureSize.Small, owner.Id), TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        }

        [Fact]
        public async Task Handle_PlayListMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(Guid.NewGuid(), PictureSize.Small), TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        }

        [Fact]
        public async Task Handle_PlayListWithoutPictures_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            playList.Pictures = null;
            await SeedAsync(owner, playList);

            var result = await CreateHandler().Handle(new GetPlayListCoverQuery(playList.Id, PictureSize.Small, owner.Id), TestContext.Current.CancellationToken);

            Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        }
    }
}
