using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Users;
using Musify.Application.Users.Responses;
using Musify.Domain.Entities.Users;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Users
{
    public sealed class GetUsersQueryHandlerTests : HandlerTestBase
    {
        GetUsersQueryHandler CreateHandler() => new GetUsersQueryHandler(Database);

        [Fact]
        public async Task Handle_NoSearch_ReturnsEveryUser()
        {
            await SeedAsync(TestEntities.User(1, "alice"), TestEntities.User(2, "bob"));

            var result = await CreateHandler().Handle(new GetUsersQuery(PageNumber: 1, PageSize: 10, UsernameSearch: null, ViewerId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(2, result.AssertSuccess<PaginatedResponse<UserSummaryResponse>>().TotalItemCount);
        }

        [Fact]
        public async Task Handle_UsernameSearch_ReturnsOnlyMatches()
        {
            await SeedAsync(TestEntities.User(1, "alice-wonderland"), TestEntities.User(2, "bob-builder"));

            var result = await CreateHandler().Handle(new GetUsersQuery(PageNumber: 1, PageSize: 10, UsernameSearch: "alice", ViewerId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var user = Assert.Single(result.AssertSuccess<PaginatedResponse<UserSummaryResponse>>().Items);
            Assert.Equal(1, user.Id);
        }

        [Fact]
        public async Task Handle_Viewer_MarksFollowedUsers()
        {
            await SeedAsync(
                TestEntities.User(1, "viewer"), TestEntities.User(2, "alice"), TestEntities.User(3, "bob"),
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = 1, FollowedId = 2 });

            var result = await CreateHandler().Handle(new GetUsersQuery(PageNumber: 1, PageSize: 10, UsernameSearch: null, ViewerId: 1), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.All(result.AssertSuccess<PaginatedResponse<UserSummaryResponse>>().Items, item => Assert.Equal(item.Id == 2, item.IsFollowedByViewer));
        }

        [Fact]
        public async Task Handle_UsernameSearch_ReturnsTheClosestNamesFirstWithTheirFollowers()
        {
            await SeedAsync(
                TestEntities.User(1, "a-luna"), TestEntities.User(2, "luna-park"), TestEntities.User(3, "luna"),
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = 1, FollowedId = 3 },
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = 2, FollowedId = 3 });

            var result = await CreateHandler().Handle(
                new GetUsersQuery(PageNumber: 1, PageSize: 10, UsernameSearch: "luna", ViewerId: null),
                TestContext.Current.CancellationToken);

            var items = result.AssertSuccess<PaginatedResponse<UserSummaryResponse>>().Items;
            Assert.Equal(["luna", "luna-park", "a-luna"], items.Select(user => user.Name));
            Assert.Equal([2, 0, 0], items.Select(user => user.FollowersCount));
        }
    }
}
