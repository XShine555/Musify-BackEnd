using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class GetPlayListsByUserIdQueryHandlerTests : HandlerTestBase
    {
        GetPlayListsByUserIdQueryHandler CreateHandler() => new GetPlayListsByUserIdQueryHandler(Database);

        [Fact]
        public async Task Handle_CountsOnlyTracksVisibleInThePlayList()
        {
            var owner = TestEntities.User();
            var playList = TestEntities.PlayList(owner.Id);
            var active = TestEntities.Track(owner, "Active");
            var removing = TestEntities.Track(owner, "Removing", lifeCycleStatus: LifeCycleStatus.Removing);
            await SeedAsync(
                owner, playList, active, removing,
                new PlayListHasTrack { PlayListId = playList.Id, TrackId = active.Id, Position = 0, AddedAt = TestClock.Now },
                new PlayListHasTrack { PlayListId = playList.Id, TrackId = removing.Id, Position = 1, AddedAt = TestClock.Now });

            var cancellationToken = TestContext.Current.CancellationToken;
            var list = (await CreateHandler().Handle(
                new GetPlayListsByUserIdQuery(owner.Id, null, 1, 10, OnlyPublic: false, RequestingUserId: owner.Id), cancellationToken))
                .AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>();
            var tracks = (await new GetPlayListTracksQueryHandler(Database, new PlayListAccess(Database)).Handle(
                new GetPlayListTracksQuery(playList.Id, 1, 1, owner.Id), cancellationToken))
                .AssertSuccess<PaginatedResponse<AddedTrackApplicationResponse>>();

            Assert.Equal(1, tracks.TotalItemCount);
            Assert.Equal(tracks.TotalItemCount, Assert.Single(list.Items).TrackCount);
        }

        [Fact]
        public async Task Handle_ReturnsOnlyActivePlayListsForThatUser()
        {
            var owner = TestEntities.User(1, "owner");
            var other = TestEntities.User(2, "other");
            await SeedAsync(
                owner, other,
                TestEntities.PlayList(owner.Id, "Mine"),
                TestEntities.PlayList(owner.Id, "Being removed", lifeCycleStatus: LifeCycleStatus.Removing),
                TestEntities.PlayList(other.Id, "Theirs"));

            var result = await CreateHandler().Handle(new GetPlayListsByUserIdQuery(owner.Id, Name: null, PageNumber: 1, PageSize: 10, OnlyPublic: false, RequestingUserId: owner.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var playList = Assert.Single(result.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>().Items);
            Assert.Equal("Mine", playList.Name);
        }

        [Fact]
        public async Task Handle_OnlyPublic_ReturnsOnlyPublicPlayLists()
        {
            var owner = TestEntities.User();
            await SeedAsync(
                owner,
                TestEntities.PlayList(owner.Id, "Public one", visibility: PlaylistVisibility.Public),
                TestEntities.PlayList(owner.Id, "Private one", visibility: PlaylistVisibility.Private));

            var result = await CreateHandler().Handle(new GetPlayListsByUserIdQuery(owner.Id, Name: null, PageNumber: 1, PageSize: 10, OnlyPublic: true, RequestingUserId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var playList = Assert.Single(result.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>().Items);
            Assert.Equal("Public one", playList.Name);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(2L)]
        public async Task Handle_AnotherUser_NeverSeesPrivatePlayLists(long? requestingUserId)
        {
            var owner = TestEntities.User(1, "owner");
            var other = TestEntities.User(2, "other");
            await SeedAsync(
                owner,
                other,
                TestEntities.PlayList(owner.Id, "Public one", visibility: PlaylistVisibility.Public),
                TestEntities.PlayList(owner.Id, "Private one", visibility: PlaylistVisibility.Private));

            var result = await CreateHandler().Handle(
                new GetPlayListsByUserIdQuery(owner.Id, null, 1, 10, OnlyPublic: false, requestingUserId),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>();
            Assert.Equal("Public one", Assert.Single(page.Items).Name);
            Assert.Equal(1, page.TotalItemCount);
        }

        [Fact]
        public async Task Handle_NameFilter_ReturnsOnlyMatchingPlayLists()
        {
            var owner = TestEntities.User();
            await SeedAsync(owner, TestEntities.PlayList(owner.Id, "Road Trip"), TestEntities.PlayList(owner.Id, "Study Focus"));

            var result = await CreateHandler().Handle(new GetPlayListsByUserIdQuery(owner.Id, Name: "road", PageNumber: 1, PageSize: 10, OnlyPublic: false, RequestingUserId: owner.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var playList = Assert.Single(result.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>().Items);
            Assert.Equal("Road Trip", playList.Name);
        }
    }
}
