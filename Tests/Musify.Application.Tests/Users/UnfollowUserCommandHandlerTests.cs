using Microsoft.EntityFrameworkCore;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Users;
using Musify.Domain.Entities.Users;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Users
{
    public sealed class UnfollowUserCommandHandlerTests : HandlerTestBase
    {
        UnfollowUserCommandHandler CreateHandler() => new UnfollowUserCommandHandler(Database, NoOpLogger<UnfollowUserCommandHandler>());

        [Fact]
        public async Task Handle_ExistingFollow_RemovesIt()
        {
            var follower = TestEntities.User(1, "follower");
            var followed = TestEntities.User(2, "followed");
            await SeedAsync(follower, followed, new UserFollow { CreatedAt = TestClock.Now, FollowerId = follower.Id, FollowedId = followed.Id });

            var result = await CreateHandler().Handle(new UnfollowUserCommand(follower.Id, followed.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Empty(await Database.UserFollows.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_NotFollowing_IsIdempotent()
        {
            var follower = TestEntities.User(1, "follower");
            var followed = TestEntities.User(2, "followed");
            await SeedAsync(follower, followed);

            var result = await CreateHandler().Handle(new UnfollowUserCommand(follower.Id, followed.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
        }
    }
}
