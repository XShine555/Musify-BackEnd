using Musify.Application.Administration;
using Musify.Application.Administration.Responses;
using Musify.Application.Albums;
using Musify.Application.Albums.Responses;
using Musify.Application.Genres;
using Musify.Application.Mixes;
using Musify.Application.Mixes.Responses;
using Musify.Application.PlayLists;
using Musify.Application.PlayLists.Responses;
using Musify.Application.PlayLists.Services;
using Musify.Application.Shared;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Shared
{
    /// <summary>Counts, covers and lists leave out the tracks that failed or are being removed.</summary>
    public sealed class InactiveTracksTests : HandlerTestBase
    {
        readonly User _owner = TestEntities.User();

        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task<Track> SeedTracksAsync(Func<Track, int, object> createLink, params object[] parents)
        {
            // The inactive tracks come first, so a cover that does not skip them shows them.
            var removing = TestEntities.Track(_owner, "Removing", lifeCycleStatus: LifeCycleStatus.Removing, tags: [Genre.Pop]);
            var failed = TestEntities.Track(_owner, "Failed", lifeCycleStatus: LifeCycleStatus.Failed, tags: [Genre.Pop]);
            var active = TestEntities.Track(_owner, "Active", tags: [Genre.Pop]);
            Track[] tracks = [removing, failed, active];
            await SeedAsync([_owner, .. parents, .. tracks, .. tracks.Select(createLink)]);

            return active;
        }

        [Fact]
        public async Task Albums_CountAndShowOnlyActiveTracks()
        {
            var album = TestEntities.Album(_owner.Id);
            var active = await SeedTracksAsync(
                (track, index) => new AlbumHasTrack
                {
                    AlbumId = album.Id,
                    TrackId = track.Id,
                    TrackNumber = index + 1,
                    AddedAt = TestClock.Now
                },
                album);
            Database.Add(TestEntities.ListeningHistory(_owner.Id, active.Id));
            await Database.SaveChangesAsync(Token);

            var byId = await new GetAlbumByIdQueryHandler(Database).Handle(new GetAlbumByIdQuery(album.Id), Token);
            var search = await new GetAlbumsQueryHandler(Database).Handle(new GetAlbumsQuery(null, 1, 10), Token);
            var byUser = await new GetAlbumsByUserIdQueryHandler(Database).Handle(new GetAlbumsByUserIdQuery(_owner.Id, 1, 10), Token);
            var recent = await new GetRecentlyListenedAlbumsQueryHandler(Database).Handle(new GetRecentlyListenedAlbumsQuery(_owner.Id, 10), Token);
            var changed = await new ChangeAlbumCommandHandler(Database, NoOpLogger<ChangeAlbumCommandHandler>())
                .Handle(new ChangeAlbumCommand(_owner.Id, album.Id, "Title", null, null), Token);
            AlbumApplicationResponse[] responses =
            [
                byId.AssertSuccess<AlbumApplicationResponse>(),
                Assert.Single(search.AssertSuccess<PaginatedResponse<AlbumApplicationResponse>>().Items),
                Assert.Single(byUser.AssertSuccess<PaginatedResponse<AlbumApplicationResponse>>().Items),
                Assert.Single(recent.AssertSuccess<IReadOnlyList<AlbumApplicationResponse>>()),
                changed.AssertSuccess<AlbumApplicationResponse>()
            ];

            Assert.All(responses, response =>
            {
                Assert.Equal(1, response.TrackCount);
                Assert.Equal([active.Id], response.CoverTrackIds);
            });

            var admin = await new GetAdminAlbumsQueryHandler(Database).Handle(new GetAdminAlbumsQuery(null, 1, 10), Token);
            Assert.Equal(1, Assert.Single(admin.AssertSuccess<PaginatedResponse<AdminAlbumApplicationResponse>>().Items).TrackCount);
        }

        [Fact]
        public async Task PlayLists_ShowOnlyActiveTracksInTheirCover()
        {
            var playList = TestEntities.PlayList(_owner.Id, visibility: PlaylistVisibility.Public);
            playList.FeaturedAt = TestClock.Now;
            var active = await SeedTracksAsync(
                (track, index) => new PlayListHasTrack
                {
                    PlayListId = playList.Id,
                    TrackId = track.Id,
                    Position = index,
                    AddedAt = TestClock.Now
                },
                playList);
            var access = new PlayListAccess(Database);

            var byId = await new GetPlayListByIdQueryHandler(Database, access).Handle(new GetPlayListByIdQuery(playList.Id, null), Token);
            var search = await new GetPlayListsQueryHandler(Database).Handle(new GetPlayListsQuery(null, 1, 10, null), Token);
            var byUser = await new GetPlayListsByUserIdQueryHandler(Database).Handle(
                new GetPlayListsByUserIdQuery(_owner.Id, null, 1, 10, OnlyPublic: true, RequestingUserId: null), Token);
            var featured = await new GetFeaturedPlayListQueryHandler(Database).Handle(new GetFeaturedPlayListQuery(null), Token);
            var changed = await new ChangePlayListCommandHandler(Database, access, NoOpLogger<ChangePlayListCommandHandler>())
                .Handle(new ChangePlayListCommand(_owner.Id, playList.Id, "Name", null, PlaylistVisibility.Public), Token);
            PlayListApplicationResponse[] responses =
            [
                byId.AssertSuccess<PlayListApplicationResponse>(),
                Assert.Single(search.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>().Items),
                Assert.Single(byUser.AssertSuccess<PaginatedResponse<PlayListApplicationResponse>>().Items),
                featured.AssertSuccess<FeaturedPlayListApplicationResponse>().PlayList,
                changed.AssertSuccess<PlayListApplicationResponse>()
            ];

            Assert.All(responses, response =>
            {
                Assert.Equal(1, response.TrackCount);
                Assert.Equal([active.Id], response.CoverTrackIds);
            });
        }

        [Fact]
        public async Task ListeningHistory_LeavesOutInactiveTracks()
        {
            var active = await SeedTracksAsync(
                (track, index) => TestEntities.ListeningHistory(_owner.Id, track.Id, TestClock.Now.AddMinutes(-index)));

            var history = await new GetListeningHistoryQueryHandler(Database).Handle(new GetListeningHistoryQuery(_owner.Id, _owner.Id), Token);
            var last = await new GetLastTrackListenedByUserIdQueryHandler(Database).Handle(new GetLastTrackListenedByUserIdQuery(_owner.Id, _owner.Id), Token);

            Assert.Equal([active.Id], history.AssertSuccess<IReadOnlyList<TrackApplicationResponse>>().Select(track => track.Id));
            Assert.Equal(active.Id, last.AssertSuccess<TrackApplicationResponse>().Id);
        }

        [Fact]
        public async Task Mixes_CountAndListOnlyActiveTracks()
        {
            var mix = TestEntities.Mix(_owner.Id);
            var active = await SeedTracksAsync((track, index) => TestEntities.MixItem(mix.Id, track.Id, index), mix);

            var byId = await new GetMixByIdQueryHandler(Database).Handle(new GetMixByIdQuery(_owner.Id, mix.Id), Token);
            var byUser = await new GetMixesByUserIdQueryHandler(Database).Handle(new GetMixesByUserIdQuery(_owner.Id), Token);
            MixApplicationResponse[] responses =
            [
                byId.AssertSuccess<MixApplicationResponse>(),
                Assert.Single(byUser.AssertSuccess<IReadOnlyList<MixApplicationResponse>>())
            ];

            Assert.All(responses, response =>
            {
                Assert.Equal(1, response.ItemCount);
                Assert.Equal([active.Id], response.Items.Select(item => item.TrackId));
            });
        }

        [Fact]
        public async Task GeneratedMixes_LeaveOutInactiveTracks()
        {
            var active = await SeedTracksAsync((track, _) => TestEntities.ListeningHistory(_owner.Id, track.Id));
            Database.Add(new UserHasTrack { UserId = _owner.Id, TrackId = active.Id });
            await Database.SaveChangesAsync(Token);

            var result = await new GenerateMixesForUserCommandHandler(
                    Database, TestConfigurations.Mix(), NoOpLogger<GenerateMixesForUserCommandHandler>())
                .Handle(new GenerateMixesForUserCommand(_owner.Id), Token);

            result.AssertSuccess();
            Assert.Equal([active.Id], Database.MixItems.Select(item => item.TrackId));
        }

        [Fact]
        public async Task Genres_CountOnlyActiveTracks()
        {
            await SeedTracksAsync((track, _) => new UserHasTrack { UserId = _owner.Id, TrackId = track.Id });

            var genres = await new GetGenresQueryHandler(Database).Handle(new GetGenresQuery(), Token);

            Assert.Equal(1, Assert.Single(genres).TrackCount);
        }
    }
}
