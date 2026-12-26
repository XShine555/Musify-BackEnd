using Musify.Application.Albums;
using Musify.Application.Likes;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Application.Users;
using Xunit;

namespace Musify.Application.Tests.Shared
{
    public sealed class ListQueryPagingTests : HandlerTestBase
    {
        const int TooLarge = Paging.MaximumPageSize + 1;

        CancellationToken Token => TestContext.Current.CancellationToken;

        [Fact]
        public async Task Handle_PageLargerThanTheMaximum_IsRejectedByEveryList()
        {
            object?[] results =
            [
                (await new GetTracksQueryHandler(Database).Handle(new GetTracksQuery(null, 1, TooLarge, null, null), Token)).Value,
                (await new GetAlbumsQueryHandler(Database).Handle(new GetAlbumsQuery(null, 1, TooLarge), Token)).Value,
                (await new GetAlbumsByUserIdQueryHandler(Database).Handle(new GetAlbumsByUserIdQuery(1, 1, TooLarge), Token)).Value,
                (await new GetAlbumTracksQueryHandler(Database).Handle(new GetAlbumTracksQuery(Guid.NewGuid(), 1, TooLarge, null), Token)).Value,
                (await new GetRecentlyListenedAlbumsQueryHandler(Database).Handle(new GetRecentlyListenedAlbumsQuery(1, TooLarge), Token)).Value,
                (await new GetLikedTracksQueryHandler(Database).Handle(new GetLikedTracksQuery(1, 1, TooLarge), Token)).Value,
                (await new GetPlayListsQueryHandler(Database).Handle(new GetPlayListsQuery(null, 1, TooLarge, null), Token)).Value,
                (await new GetPlayListsByUserIdQueryHandler(Database).Handle(
                    new GetPlayListsByUserIdQuery(1, null, 1, TooLarge, OnlyPublic: true, RequestingUserId: null), Token)).Value,
                (await new GetPlayListTracksQueryHandler(Database, new PlayListAccess(Database)).Handle(
                    new GetPlayListTracksQuery(Guid.NewGuid(), 1, TooLarge, null), Token)).Value,
                (await new GetUsersQueryHandler(Database).Handle(new GetUsersQuery(1, TooLarge, null, null), Token)).Value,
                (await new GetUserFollowersQueryHandler(Database).Handle(new GetUserFollowersQuery(null, 1, 1, TooLarge), Token)).Value,
                (await new GetUserFollowingQueryHandler(Database).Handle(new GetUserFollowingQuery(null, 1, 1, TooLarge), Token)).Value,
            ];

            Assert.All(results, result => Assert.IsAssignableFrom<ValidationFailed>(result));
        }

        [Fact]
        public async Task GetTracksByUserId_PageLargerThanTheMaximum_IsReducedToIt()
        {
            var result = await new GetTracksByUserIdQueryHandler(Database).Handle(
                new GetTracksByUserIdQuery(1, null, 1, TooLarge, null, null, null, null), Token);

            Assert.Equal(Paging.MaximumPageSize, result.AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().PageSize);
        }
    }
}
