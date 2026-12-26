using Microsoft.EntityFrameworkCore;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Users;
using Musify.Domain.Entities.Users;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Users
{
    public sealed class FollowUserCommandHandlerTests : HandlerTestBase
    {
        FollowUserCommandHandler CreateHandler() => new FollowUserCommandHandler(Database, NoOpLogger<FollowUserCommandHandler>(), TestClock.Create());

        [Fact]
        public async Task Handle_ValidTarget_CreatesFollow()
        {
            var follower = TestEntities.User(1, "follower");
            var followed = TestEntities.User(2, "followed");
            await SeedAsync(follower, followed);

            var result = await CreateHandler().Handle(new FollowUserCommand(follower.Id, followed.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Single(await Database.UserFollows.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_AlreadyFollowing_IsIdempotent()
        {
            var follower = TestEntities.User(1, "follower");
            var followed = TestEntities.User(2, "followed");
            await SeedAsync(follower, followed, new UserFollow { CreatedAt = TestClock.Now, FollowerId = follower.Id, FollowedId = followed.Id });

            var result = await CreateHandler().Handle(new FollowUserCommand(follower.Id, followed.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Single(await Database.UserFollows.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_SelfFollow_ReturnsValidationError()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var result = await CreateHandler().Handle(new FollowUserCommand(user.Id, user.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<ValidationFailed>(result.Value);
        }

        [Fact]
        public async Task Handle_TargetMissing_ReturnsNotFound()
        {
            var follower = TestEntities.User();
            await SeedAsync(follower);

            var result = await CreateHandler().Handle(new FollowUserCommand(follower.Id, 404), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_FollowedConcurrently_SucceedsAndKeepsOneFollow()
        {
            var follower = TestEntities.User(1, "follower");
            var followed = TestEntities.User(2, "followed");
            await SeedAsync(follower, followed);
            StoreBeforeNextSave(new UserFollow { CreatedAt = TestClock.Now, FollowerId = follower.Id, FollowedId = followed.Id });

            var result = await CreateHandler().Handle(
                new FollowUserCommand(follower.Id, followed.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Single(await StoredData.UserFollows.ToListAsync(TestContext.Current.CancellationToken));
        }
    }
}
