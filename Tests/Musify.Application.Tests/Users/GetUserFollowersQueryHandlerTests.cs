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
    public sealed class GetUserFollowersQueryHandlerTests : HandlerTestBase
    {
        GetUserFollowersQueryHandler CreateHandler() => new GetUserFollowersQueryHandler(Database);

        async Task<GetUserFollowersResult> SendAsync(long? viewerId, long userId) =>
            await CreateHandler().Handle(new GetUserFollowersQuery(viewerId, userId, 1, 20), TestContext.Current.CancellationToken);

        [Fact]
        public async Task Handle_OwnProfile_ReturnsFollowers()
        {
            var user = TestEntities.User(1, "user");
            var follower = TestEntities.User(2, "follower");
            await SeedAsync(user, follower, new UserFollow { CreatedAt = TestClock.Now, FollowerId = follower.Id, FollowedId = user.Id });

            var result = await SendAsync(user.Id, user.Id);

            result.AssertSuccess();
            var item = Assert.Single(result.AssertSuccess<PaginatedResponse<UserSummaryResponse>>().Items);
            Assert.Equal(follower.Id, item.Id);
            Assert.False(item.IsFollowedByViewer);
        }

        [Fact]
        public async Task Handle_MutualFollow_ReturnsFollowersWithViewerFollowState()
        {
            var viewer = TestEntities.User(1, "viewer");
            var user = TestEntities.User(2, "user");
            var other = TestEntities.User(3, "other");
            await SeedAsync(
                viewer, user, other,
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = viewer.Id, FollowedId = user.Id },
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = user.Id, FollowedId = viewer.Id },
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = other.Id, FollowedId = user.Id },
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = viewer.Id, FollowedId = other.Id });

            var result = await SendAsync(viewer.Id, user.Id);

            result.AssertSuccess();
            Assert.Equal(2, result.AssertSuccess<PaginatedResponse<UserSummaryResponse>>().TotalItemCount);
            Assert.All(result.AssertSuccess<PaginatedResponse<UserSummaryResponse>>().Items, item => Assert.Equal(item.Id == other.Id, item.IsFollowedByViewer));
        }

        [Fact]
        public async Task Handle_ViewerFollowsButNotFollowedBack_ReturnsForbidden()
        {
            var viewer = TestEntities.User(1, "viewer");
            var user = TestEntities.User(2, "user");
            await SeedAsync(viewer, user, new UserFollow { CreatedAt = TestClock.Now, FollowerId = viewer.Id, FollowedId = user.Id });

            var result = await SendAsync(viewer.Id, user.Id);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
        }

        [Fact]
        public async Task Handle_FollowedByUserButNotFollowingBack_ReturnsForbidden()
        {
            var viewer = TestEntities.User(1, "viewer");
            var user = TestEntities.User(2, "user");
            await SeedAsync(viewer, user, new UserFollow { CreatedAt = TestClock.Now, FollowerId = user.Id, FollowedId = viewer.Id });

            var result = await SendAsync(viewer.Id, user.Id);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
        }

        [Fact]
        public async Task Handle_Anonymous_ReturnsForbidden()
        {
            await SeedAsync(TestEntities.User(1, "user"));

            var result = await SendAsync(null, 1);

            Assert.IsAssignableFrom<Forbidden>(result.Value);
        }

        [Fact]
        public async Task Handle_UserMissing_ReturnsNotFound()
        {
            var result = await SendAsync(1, 404);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
