using Microsoft.EntityFrameworkCore;
using Musify.Application.Likes;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Likes
{
    public sealed class ToggleTrackLikeCommandHandlerTests : HandlerTestBase
    {
        ToggleTrackLikeCommandHandler CreateHandler() =>
            new(Database, NoOpLogger<ToggleTrackLikeCommandHandler>(), TestClock.Create());

        [Fact]
        public async Task Handle_TrackNotLiked_LikesIt()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(
                new ToggleTrackLikeCommand(owner.Id, track.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.True(result.AssertSuccess<bool>());
            Assert.Single(await Database.TrackLikes.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_TrackAlreadyLiked_UnlikesIt()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track, new TrackLike { CreatedAt = TestClock.Now, UserId = owner.Id, TrackId = track.Id });

            var result = await CreateHandler().Handle(
                new ToggleTrackLikeCommand(owner.Id, track.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.False(result.AssertSuccess<bool>());
            Assert.Empty(await Database.TrackLikes.ToListAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            await SeedAsync(owner);

            var result = await CreateHandler().Handle(
                new ToggleTrackLikeCommand(owner.Id, Guid.NewGuid()), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_TrackLikedConcurrently_ReturnsConflictAndKeepsOneLike()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);
            StoreBeforeNextSave(new TrackLike { CreatedAt = TestClock.Now, UserId = owner.Id, TrackId = track.Id });

            var result = await CreateHandler().Handle(
                new ToggleTrackLikeCommand(owner.Id, track.Id), TestContext.Current.CancellationToken);

            result.AssertError<Conflict>();
            Assert.Single(await StoredData.TrackLikes.ToListAsync(TestContext.Current.CancellationToken));
        }
    }
}
