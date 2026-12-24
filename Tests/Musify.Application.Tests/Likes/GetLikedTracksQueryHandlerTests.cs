using Musify.Application.Likes;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Likes
{
    public sealed class GetLikedTracksQueryHandlerTests : HandlerTestBase
    {
        GetLikedTracksQueryHandler CreateHandler() => new GetLikedTracksQueryHandler(Database);

        [Fact]
        public async Task Handle_MultipleLikes_ReturnsMostRecentFirst()
        {
            var owner = TestEntities.User();
            var older = TestEntities.Track(owner, "Older like");
            var newer = TestEntities.Track(owner, "Newer like");
            await SeedAsync(
                owner, older, newer,
                new TrackLike { UserId = owner.Id, TrackId = older.Id, CreatedAt = TestClock.Now.AddMinutes(-10) },
                new TrackLike { UserId = owner.Id, TrackId = newer.Id, CreatedAt = TestClock.Now });

            var result = await CreateHandler().Handle(new GetLikedTracksQuery(owner.Id, 1, 10), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            var items = result.AssertSuccess<PaginatedResponse<AddedTrackApplicationResponse>>().Items;
            Assert.Equal(["Newer like", "Older like"], items.Select(item => item.Track.Title));
            Assert.Equal([TestClock.Now, TestClock.Now.AddMinutes(-10)], items.Select(item => item.AddedAt));
        }

        [Fact]
        public async Task Handle_NoLikes_ReturnsEmpty()
        {
            var owner = TestEntities.User();
            await SeedAsync(owner);

            var result = await CreateHandler().Handle(new GetLikedTracksQuery(owner.Id, 1, 10), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Empty(result.AssertSuccess<PaginatedResponse<AddedTrackApplicationResponse>>().Items);
        }

        [Fact]
        public async Task Handle_OtherUsersLikes_AreExcluded()
        {
            var owner = TestEntities.User(1, "owner");
            var stranger = TestEntities.User(2, "stranger");
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, stranger, track, new TrackLike { CreatedAt = TestClock.Now, UserId = stranger.Id, TrackId = track.Id });

            var result = await CreateHandler().Handle(new GetLikedTracksQuery(owner.Id, 1, 10), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Empty(result.AssertSuccess<PaginatedResponse<AddedTrackApplicationResponse>>().Items);
        }
    }
}
