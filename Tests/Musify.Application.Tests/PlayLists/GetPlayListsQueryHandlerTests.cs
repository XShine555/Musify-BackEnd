using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Application.Tests.PlayLists
{
    public sealed class GetPlayListsQueryHandlerTests : HandlerTestBase
    {
        GetPlayListsQueryHandler CreateHandler() => new GetPlayListsQueryHandler(Database);

        [Fact]
        public async Task Handle_ReturnsOnlyPublicActivePlayListsPaged()
        {
            var owner = TestEntities.User();
            await SeedAsync(
                owner,
                TestEntities.PlayList(owner.Id, "One", visibility: PlaylistVisibility.Public),
                TestEntities.PlayList(owner.Id, "Two", visibility: PlaylistVisibility.Public),
                TestEntities.PlayList(owner.Id, "Hidden", visibility: PlaylistVisibility.Private),
                TestEntities.PlayList(owner.Id, "Removing", lifeCycleStatus: LifeCycleStatus.Removing, visibility: PlaylistVisibility.Public));

            var result = await CreateHandler().Handle(new GetPlayListsQuery(Name: null, PageNumber: 1, PageSize: 10, RequestingUserId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(2, result.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>().TotalItemCount);
        }

        [Fact]
        public async Task Handle_NoPlayLists_ReturnsEmptyPage()
        {
            var result = await CreateHandler().Handle(new GetPlayListsQuery(Name: null, PageNumber: 1, PageSize: 10, RequestingUserId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Empty(result.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>().Items);
        }

        [Fact]
        public async Task Handle_Name_ReturnsTheClosestNamesFirstWithTheirOwner()
        {
            var owner = TestEntities.User(1, "ana");
            await SeedAsync(
                owner,
                TestEntities.PlayList(owner.Id, "My Summer", visibility: PlaylistVisibility.Public),
                TestEntities.PlayList(owner.Id, "Summer Hits", visibility: PlaylistVisibility.Public),
                TestEntities.PlayList(owner.Id, "Summer", visibility: PlaylistVisibility.Public),
                TestEntities.PlayList(owner.Id, "Winter", visibility: PlaylistVisibility.Public),
                TestEntities.PlayList(owner.Id, "Secret Summer", visibility: PlaylistVisibility.Private));

            var result = await CreateHandler().Handle(
                new GetPlayListsQuery(" summer ", PageNumber: 1, PageSize: 10, RequestingUserId: null),
                TestContext.Current.CancellationToken);

            var items = result.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>().Items;
            Assert.Equal(["Summer", "Summer Hits", "My Summer"], items.Select(playList => playList.Name));
            Assert.All(items, playList => Assert.Equal("ana", playList.OwnerName));
        }
    }
}
