using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Users;
using Musify.Application.Users.Responses;
using Musify.Domain.Entities.Users;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Users
{
    public sealed class GetUserProfileQueryHandlerTests : HandlerTestBase
    {
        GetUserProfileQueryHandler CreateHandler() => new GetUserProfileQueryHandler(Database);

        [Fact]
        public async Task Handle_ExistingUser_ReturnsFollowerAndFollowingCounts()
        {
            var user = TestEntities.User(1, "user");
            var followerA = TestEntities.User(2, "followerA");
            var followerB = TestEntities.User(3, "followerB");
            var followed = TestEntities.User(4, "followed");
            await SeedAsync(
                user, followerA, followerB, followed,
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = followerA.Id, FollowedId = user.Id },
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = followerB.Id, FollowedId = user.Id },
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = user.Id, FollowedId = followed.Id });

            var result = await CreateHandler().Handle(new GetUserProfileQuery(user.Id, ViewerId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal(2, result.AssertSuccess<UserProfileResponse>().FollowersCount);
            Assert.Equal(1, result.AssertSuccess<UserProfileResponse>().FollowingCount);
        }

        [Fact]
        public async Task Handle_MutualFollow_ViewerCanSeeFollowersAndIsFollowing()
        {
            var viewer = TestEntities.User(1, "viewer");
            var user = TestEntities.User(2, "user");
            await SeedAsync(
                viewer, user,
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = viewer.Id, FollowedId = user.Id },
                new UserFollow { CreatedAt = TestClock.Now, FollowerId = user.Id, FollowedId = viewer.Id });

            var result = await CreateHandler().Handle(new GetUserProfileQuery(user.Id, viewer.Id), TestContext.Current.CancellationToken);

            Assert.True(result.AssertSuccess<UserProfileResponse>().IsFollowing);
            Assert.True(result.AssertSuccess<UserProfileResponse>().CanViewFollowers);
        }

        [Fact]
        public async Task Handle_OneWayFollow_ViewerCannotSeeFollowers()
        {
            var viewer = TestEntities.User(1, "viewer");
            var user = TestEntities.User(2, "user");
            await SeedAsync(viewer, user, new UserFollow { CreatedAt = TestClock.Now, FollowerId = viewer.Id, FollowedId = user.Id });

            var result = await CreateHandler().Handle(new GetUserProfileQuery(user.Id, viewer.Id), TestContext.Current.CancellationToken);

            Assert.True(result.AssertSuccess<UserProfileResponse>().IsFollowing);
            Assert.False(result.AssertSuccess<UserProfileResponse>().CanViewFollowers);
        }

        [Fact]
        public async Task Handle_OwnProfile_CanSeeFollowersButIsNotFollowing()
        {
            await SeedAsync(TestEntities.User(1, "user"));

            var result = await CreateHandler().Handle(new GetUserProfileQuery(1, 1), TestContext.Current.CancellationToken);

            Assert.False(result.AssertSuccess<UserProfileResponse>().IsFollowing);
            Assert.True(result.AssertSuccess<UserProfileResponse>().CanViewFollowers);
        }

        [Fact]
        public async Task Handle_UserMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetUserProfileQuery(404, ViewerId: null), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }
    }
}
