using Musify.Application.PlayLists;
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

            var result = await CreateHandler().Handle(new GetPlayListsQuery(PageNumber: 1, PageSize: 10), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(2, result.AssertSuccess().TotalItemCount);
        }

        [Fact]
        public async Task Handle_NoPlayLists_ReturnsEmptyPage()
        {
            var result = await CreateHandler().Handle(new GetPlayListsQuery(PageNumber: 1, PageSize: 10), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Empty(result.AssertSuccess().Items);
        }
    }
}
