using Musify.Application.Albums;
using Musify.Application.Albums.Responses;
using Musify.Application.Likes;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks.Responses;
using Musify.Application.Users;
using Musify.Application.Users.Responses;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Shared
{
    /// <summary>
    /// The rows of each list have the same value in the field that orders it, and are saved from the last id to the
    /// first, so only the tie-break by id gives the expected order. Small pages show it: a page is cut before the
    /// order that EF Core adds to load collections.
    /// </summary>
    public sealed class PagedListOrderTests : HandlerTestBase
    {
        const int ItemCount = 5;

        const int PageSize = 2;

        readonly User _owner = TestEntities.User();

        CancellationToken Token => TestContext.Current.CancellationToken;

        static Guid[] CreateDescendingIds() =>
            Enumerable.Range(1, ItemCount)
                .Reverse()
                .Select(number => new Guid(number, 0, 0, new byte[8]))
                .ToArray();

        static async Task<List<T>> ReadPagesAsync<T>(Func<int, Task<IEnumerable<T>>> readPageAsync)
        {
            var items = new List<T>();
            for (var pageNumber = 1; (pageNumber - 1) * PageSize < ItemCount; pageNumber++)
                items.AddRange(await readPageAsync(pageNumber));

            return items;
        }

        async Task SeedInOrderAsync(IEnumerable<object> entities)
        {
            foreach (var entity in entities)
                await SeedAsync(entity);
        }

        [Fact]
        public async Task TrackLists_BreakTiesById()
        {
            var ids = CreateDescendingIds();
            var tracks = ids.Select(_ => TestEntities.Track(_owner)).ToArray();
            var album = TestEntities.Album(_owner.Id);
            var playList = TestEntities.PlayList(_owner.Id, visibility: PlaylistVisibility.Public);
            await SeedAsync([_owner, album, playList, .. tracks]);
            await SeedInOrderAsync(ids.Select((id, index) => new TrackLike
            {
                Id = id,
                UserId = _owner.Id,
                TrackId = tracks[index].Id,
                CreatedAt = TestClock.Now
            }));
            await SeedInOrderAsync(ids.Select((id, index) => new AlbumHasTrack
            {
                Id = id,
                AlbumId = album.Id,
                TrackId = tracks[index].Id,
                TrackNumber = 1,
                AddedAt = TestClock.Now
            }));
            await SeedInOrderAsync(ids.Select((id, index) => new PlayListHasTrack
            {
                Id = id,
                PlayListId = playList.Id,
                TrackId = tracks[index].Id,
                Position = 0,
                AddedAt = TestClock.Now
            }));
            var expected = tracks.Reverse().Select(track => track.Id).ToArray();

            Assert.Equal(expected, await ReadPagesAsync(async pageNumber =>
                (await new GetLikedTracksQueryHandler(Database)
                    .Handle(new GetLikedTracksQuery(_owner.Id, pageNumber, PageSize), Token))
                .AssertSuccess<PaginatedResponse<AddedTrackApplicationResponse>>().Items.Select(item => item.Track.Id)));
            Assert.Equal(expected, await ReadPagesAsync(async pageNumber =>
                (await new GetAlbumTracksQueryHandler(Database)
                    .Handle(new GetAlbumTracksQuery(album.Id, pageNumber, PageSize, null), Token))
                .AssertSuccess<PaginatedResponse<TrackApplicationResponse>>().Items.Select(track => track.Id)));
            Assert.Equal(expected, await ReadPagesAsync(async pageNumber =>
                (await new GetPlayListTracksQueryHandler(Database, new PlayListAccess(Database))
                    .Handle(new GetPlayListTracksQuery(playList.Id, pageNumber, PageSize, null), Token))
                .AssertSuccess<PaginatedResponse<AddedTrackApplicationResponse>>().Items.Select(item => item.Track.Id)));
        }

        [Fact]
        public async Task CollectionLists_BreakTiesById()
        {
            var ids = CreateDescendingIds();
            await SeedAsync(_owner);
            foreach (var id in ids)
            {
                var album = TestEntities.Album(_owner.Id);
                album.Id = id;
                var playList = TestEntities.PlayList(_owner.Id);
                playList.Id = id;
                await SeedAsync(album, playList);
            }

            Assert.Equal(ids.Reverse(), await ReadPagesAsync(async pageNumber =>
                (await new GetAlbumsByUserIdQueryHandler(Database)
                    .Handle(new GetAlbumsByUserIdQuery(_owner.Id, pageNumber, PageSize), Token))
                .AssertSuccess<PaginatedResponse<AlbumApplicationResponse>>().Items.Select(album => album.Id)));
            Assert.Equal(ids.Reverse(), await ReadPagesAsync(async pageNumber =>
                (await new GetPlayListsByUserIdQueryHandler(Database).Handle(
                    new GetPlayListsByUserIdQuery(_owner.Id, null, pageNumber, PageSize, OnlyPublic: false, _owner.Id), Token))
                .AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>().Items.Select(playList => playList.Id)));
        }

        [Fact]
        public async Task FollowLists_BreakTiesById()
        {
            var ids = CreateDescendingIds();
            await SeedAsync(_owner);
            var users = ids.Select((_, index) => TestEntities.User(100 - index, "same-name")).ToArray();
            await SeedInOrderAsync(users);
            await SeedInOrderAsync(ids.Select((id, index) => new UserFollow
            {
                Id = id,
                FollowerId = users[index].Id,
                FollowedId = _owner.Id,
                CreatedAt = TestClock.Now
            }));
            // These ids go the opposite way to the users, which the index of the follows already orders.
            await SeedInOrderAsync(users.Select((user, index) => new UserFollow
            {
                Id = new Guid(100 + index, 0, 0, new byte[8]),
                FollowerId = _owner.Id,
                FollowedId = user.Id,
                CreatedAt = TestClock.Now
            }));

            Assert.Equal(users.Reverse().Select(user => user.Id), await ReadPagesAsync(async pageNumber =>
                (await new GetUserFollowersQueryHandler(Database)
                    .Handle(new GetUserFollowersQuery(_owner.Id, _owner.Id, pageNumber, PageSize), Token))
                .AssertSuccess<PaginatedResponse<UserSummaryResponse>>().Items.Select(user => user.Id)));
            Assert.Equal(users.Select(user => user.Id), await ReadPagesAsync(async pageNumber =>
                (await new GetUserFollowingQueryHandler(Database)
                    .Handle(new GetUserFollowingQuery(_owner.Id, _owner.Id, pageNumber, PageSize), Token))
                .AssertSuccess<PaginatedResponse<UserSummaryResponse>>().Items.Select(user => user.Id)));
        }
    }
}
