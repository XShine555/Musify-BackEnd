using Musify.Application.Administration;
using Musify.Application.Administration.Models;
using Musify.Application.Administration.Responses;
using Musify.Application.Configuration;
using Musify.Application.Shared;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.Administration;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Administration
{
    public sealed class AdminQueryHandlerTests : HandlerTestBase
    {
        static AdminActivity Activity(
            long actorUserId,
            string resourceName,
            string reason,
            DateTime occurredAt) =>
            new AdminActivity
            {
                ActorUserId = actorUserId,
                ResourceKind = AdminResourceKind.Track,
                ResourceId = Guid.NewGuid(),
                ResourceName = resourceName,
                Change = AdminChange.Updated,
                Reason = reason,
                OccurredAt = occurredAt
            };

        [Fact]
        public async Task GetAdminTracks_ReturnsTracksOfEveryUserIncludingInactiveOnes()
        {
            var first = TestEntities.User(1, "first");
            var second = TestEntities.User(2, "second");
            await SeedAsync(
                first,
                second,
                TestEntities.Track(first, "Alpha"),
                TestEntities.Track(second, "Beta", lifeCycleStatus: LifeCycleStatus.Removing));

            var result = await new GetAdminTracksQueryHandler(Database).Handle(
                new GetAdminTracksQuery(null, null, null, null, 1, 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<AdminTrackApplicationResponse>>();
            Assert.Equal(2, page.TotalItemCount);
            Assert.Contains(page.Items, item => item.LifeCycleStatus == LifeCycleStatus.Removing);
            Assert.All(page.Items, item => Assert.NotEmpty(item.OwnerName));
        }

        [Fact]
        public async Task GetAdminTracks_SearchMatchesTitleOrOwnerName()
        {
            var first = TestEntities.User(1, "melody-maker");
            var second = TestEntities.User(2, "second");
            await SeedAsync(
                first,
                second,
                TestEntities.Track(first, "Alpha"),
                TestEntities.Track(second, "Melody Line"),
                TestEntities.Track(second, "Unrelated"));

            var result = await new GetAdminTracksQueryHandler(Database).Handle(
                new GetAdminTracksQuery("  melody ", null, null, null, 1, 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<AdminTrackApplicationResponse>>();
            Assert.Equal(["Alpha", "Melody Line"], page.Items.Select(item => item.Title).Order());
        }

        [Fact]
        public async Task GetAdminTracks_OwnerFilterKeepsOnlyThoseOwners()
        {
            var first = TestEntities.User(1, "first");
            var second = TestEntities.User(2, "second");
            var third = TestEntities.User(3, "third");
            await SeedAsync(
                first,
                second,
                third,
                TestEntities.Track(first, "Alpha"),
                TestEntities.Track(second, "Beta"),
                TestEntities.Track(third, "Gamma"));

            var result = await new GetAdminTracksQueryHandler(Database).Handle(
                new GetAdminTracksQuery(null, [second.Id, third.Id], null, null, 1, 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<AdminTrackApplicationResponse>>();
            Assert.Equal(["Beta", "Gamma"], page.Items.Select(item => item.Title).Order());
        }

        [Fact]
        public async Task GetAdminTracks_TooManyOwners_ReturnsValidationFailed()
        {
            var ownerUserIds = Enumerable
                .Range(1, GetAdminTracksQueryHandler.MaximumOwnerFilterCount + 1)
                .Select(id => (long)id)
                .ToList();

            var result = await new GetAdminTracksQueryHandler(Database).Handle(
                new GetAdminTracksQuery(null, ownerUserIds, null, null, 1, 10),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
        }

        [Fact]
        public async Task GetAdminTracks_GenreFilterKeepsTracksTaggedWithThatGenre()
        {
            var owner = TestEntities.User(1, "owner");
            await SeedAsync(
                owner,
                TestEntities.Track(owner, "Alpha", tags: [Genre.Pop]),
                TestEntities.Track(owner, "Beta", tags: [Genre.Rock, Genre.Indie]),
                TestEntities.Track(owner, "Gamma", tags: [Genre.Indie]));

            var result = await new GetAdminTracksQueryHandler(Database).Handle(
                new GetAdminTracksQuery(null, null, Genre.Indie, null, 1, 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<AdminTrackApplicationResponse>>();
            Assert.Equal(["Beta", "Gamma"], page.Items.Select(item => item.Title).Order());
        }

        [Theory]
        [InlineData(AdminTrackPublicationStatus.Published, new[] { "Playable" })]
        [InlineData(AdminTrackPublicationStatus.Draft, new[] { "Pending", "Removing" })]
        public async Task GetAdminTracks_StatusFilterSplitsPlayableTracksFromTheRest(
            AdminTrackPublicationStatus status,
            string[] expectedTitles)
        {
            var owner = TestEntities.User(1, "owner");
            await SeedAsync(
                owner,
                TestEntities.Track(owner, "Playable"),
                TestEntities.Track(owner, "Pending", audio: TestEntities.PendingAudio()),
                TestEntities.Track(owner, "Removing", lifeCycleStatus: LifeCycleStatus.Removing));

            var result = await new GetAdminTracksQueryHandler(Database).Handle(
                new GetAdminTracksQuery(null, null, null, status, 1, 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<AdminTrackApplicationResponse>>();
            Assert.Equal(expectedTitles, page.Items.Select(item => item.Title).Order());
        }

        [Theory]
        [InlineData(0, 10)]
        [InlineData(1, 0)]
        [InlineData(1, 101)]
        public async Task GetAdminTracks_InvalidPaging_ReturnsValidationFailed(int pageNumber, int pageSize)
        {
            var result = await new GetAdminTracksQueryHandler(Database).Handle(
                new GetAdminTracksQuery(null, null, null, null, pageNumber, pageSize),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
        }

        [Fact]
        public async Task GetAdminPlayLists_IncludesPrivateOnesWithOwnerAndTrackCount()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            var privatePlayList = TestEntities.PlayList(owner.Id, "Secret", visibility: PlaylistVisibility.Private);
            var publicPlayList = TestEntities.PlayList(owner.Id, "Open", visibility: PlaylistVisibility.Public);
            await SeedAsync(owner, track, privatePlayList, publicPlayList);
            await SeedAsync(new Musify.Domain.Entities.PlayLists.PlayListHasTrack
            {
                PlayListId = privatePlayList.Id,
                TrackId = track.Id,
                AddedAt = TestClock.Now
            });

            var result = await new GetAdminPlayListsQueryHandler(Database).Handle(
                new GetAdminPlayListsQuery(null, 1, 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<AdminPlayListApplicationResponse>>();
            Assert.Equal(2, page.TotalItemCount);
            var secret = Assert.Single(page.Items, item => item.Name == "Secret");
            Assert.Equal(1, secret.TrackCount);
            Assert.Equal("owner", secret.OwnerName);
            Assert.Equal(PlaylistVisibility.Private, secret.Visibility);
        }

        [Fact]
        public async Task GetAdminPlayLists_SearchMatchesName()
        {
            var owner = TestEntities.User(1, "owner");
            await SeedAsync(
                owner,
                TestEntities.PlayList(owner.Id, "Workout"),
                TestEntities.PlayList(owner.Id, "Chill"));

            var result = await new GetAdminPlayListsQueryHandler(Database).Handle(
                new GetAdminPlayListsQuery("work", 1, 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<AdminPlayListApplicationResponse>>();
            Assert.Equal("Workout", Assert.Single(page.Items).Name);
        }

        [Fact]
        public async Task GetAdminAlbums_ReturnsAlbumsWithOwnerAndTrackCount()
        {
            var owner = TestEntities.User(1, "owner");
            var track = TestEntities.Track(owner);
            var album = TestEntities.Album(owner.Id, "Debut");
            await SeedAsync(owner, track, album, TestEntities.Album(owner.Id, "Other"));
            await SeedAsync(new Musify.Domain.Entities.Albums.AlbumHasTrack
            {
                AlbumId = album.Id,
                TrackId = track.Id,
                AddedAt = TestClock.Now
            });

            var result = await new GetAdminAlbumsQueryHandler(Database).Handle(
                new GetAdminAlbumsQuery("debut", 1, 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<AdminAlbumApplicationResponse>>();
            var item = Assert.Single(page.Items);
            Assert.Equal("Debut", item.Title);
            Assert.Equal(1, item.TrackCount);
            Assert.Equal("owner", item.OwnerName);
        }

        [Fact]
        public async Task GetAdminPlayListTracks_ReturnsEveryActiveTrackOfAPrivatePlayListInOrder()
        {
            var owner = TestEntities.User(1, "owner");
            var first = TestEntities.Track(owner, "First");
            var second = TestEntities.Track(owner, "Second");
            var removed = TestEntities.Track(owner, "Removed", lifeCycleStatus: LifeCycleStatus.Removing);
            var playList = TestEntities.PlayList(owner.Id, "Secret", visibility: PlaylistVisibility.Private);
            await SeedAsync(owner, first, second, removed, playList);
            await SeedAsync(
                PlayListLink(playList.Id, second.Id, position: 0),
                PlayListLink(playList.Id, removed.Id, position: 1),
                PlayListLink(playList.Id, first.Id, position: 2));

            var result = await new GetAdminPlayListTracksQueryHandler(Database).Handle(
                new GetAdminPlayListTracksQuery(playList.Id),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<AdminCollectionTracksApplicationResponse>();
            Assert.Equal(["Second", "First"], response.Tracks.Select(track => track.Title));
            Assert.All(response.Tracks, track => Assert.Equal("owner", track.OwnerName));
        }

        [Fact]
        public async Task GetAdminPlayListTracks_UnknownPlayList_ReturnsNotFound()
        {
            var result = await new GetAdminPlayListTracksQueryHandler(Database).Handle(
                new GetAdminPlayListTracksQuery(Guid.NewGuid()),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }

        [Fact]
        public async Task GetAdminAlbumTracks_ReturnsEveryActiveTrackInTrackNumberOrder()
        {
            var owner = TestEntities.User(1, "owner");
            var first = TestEntities.Track(owner, "First");
            var second = TestEntities.Track(owner, "Second");
            var album = TestEntities.Album(owner.Id, "Debut");
            await SeedAsync(owner, first, second, album);
            await SeedAsync(
                AlbumLink(album.Id, first.Id, trackNumber: 2),
                AlbumLink(album.Id, second.Id, trackNumber: 1));

            var result = await new GetAdminAlbumTracksQueryHandler(Database).Handle(
                new GetAdminAlbumTracksQuery(album.Id),
                TestContext.Current.CancellationToken);

            var response = result.AssertSuccess<AdminCollectionTracksApplicationResponse>();
            Assert.Equal([second.Id, first.Id], response.Tracks.Select(track => track.Id));
        }

        [Fact]
        public async Task GetAdminAlbumTracks_UnknownAlbum_ReturnsNotFound()
        {
            var result = await new GetAdminAlbumTracksQueryHandler(Database).Handle(
                new GetAdminAlbumTracksQuery(Guid.NewGuid()),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }

        static PlayListHasTrack PlayListLink(Guid playListId, Guid trackId, int position) =>
            new PlayListHasTrack
            {
                PlayListId = playListId,
                TrackId = trackId,
                Position = position,
                AddedAt = TestClock.Now
            };

        static AlbumHasTrack AlbumLink(Guid albumId, Guid trackId, int trackNumber) =>
            new AlbumHasTrack
            {
                AlbumId = albumId,
                TrackId = trackId,
                TrackNumber = trackNumber,
                AddedAt = TestClock.Now
            };

        [Fact]
        public async Task GetAdminUsers_ReturnsUsersWithTheirRoles()
        {
            var administrator = TestEntities.User(1, "alice");
            administrator.Role = UserRole.Administrator;
            var listener = TestEntities.User(2, "bob");
            listener.Role = UserRole.Listener;
            await SeedAsync(administrator, listener);

            var result = await new GetAdminUsersQueryHandler(Database).Handle(
                new GetAdminUsersQuery(null, 1, 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<AdminUserApplicationResponse>>();
            Assert.Equal([UserRole.Administrator, UserRole.Listener], page.Items.Select(item => item.Role));
        }

        [Fact]
        public async Task GetAdminUsers_SearchMatchesName()
        {
            await SeedAsync(TestEntities.User(1, "alice"), TestEntities.User(2, "bob"));

            var result = await new GetAdminUsersQueryHandler(Database).Handle(
                new GetAdminUsersQuery("BO", 1, 10),
                TestContext.Current.CancellationToken);

            var page = result.AssertSuccess<PaginatedResponse<AdminUserApplicationResponse>>();
            Assert.Equal("bob", Assert.Single(page.Items).Name);
        }

        [Fact]
        public async Task GetAdminActivity_ReturnsNewestFirstAndSearchesNameReasonAndActor()
        {
            var actor = TestEntities.User(1, "moderator");
            await SeedAsync(
                actor,
                Activity(actor.Id, "Old Song", "Typo", TestClock.Now.AddHours(-2)),
                Activity(actor.Id, "New Song", "Copyright claim", TestClock.Now));

            var handler = new GetAdminActivityQueryHandler(Database);

            var all = (await handler.Handle(new GetAdminActivityQuery(null, 1, 10), TestContext.Current.CancellationToken))
                .AssertSuccess<PaginatedResponse<AdminActivityApplicationResponse>>();
            Assert.Equal(["New Song", "Old Song"], all.Items.Select(item => item.ResourceName));
            Assert.All(all.Items, item => Assert.Equal("moderator", item.ActorName));

            var byReason = (await handler.Handle(new GetAdminActivityQuery("copyright", 1, 10), TestContext.Current.CancellationToken))
                .AssertSuccess<PaginatedResponse<AdminActivityApplicationResponse>>();
            Assert.Equal("New Song", Assert.Single(byReason.Items).ResourceName);

            var byName = (await handler.Handle(new GetAdminActivityQuery("old", 1, 10), TestContext.Current.CancellationToken))
                .AssertSuccess<PaginatedResponse<AdminActivityApplicationResponse>>();
            Assert.Equal("Old Song", Assert.Single(byName.Items).ResourceName);

            var byActor = (await handler.Handle(new GetAdminActivityQuery("MODERATOR", 1, 10), TestContext.Current.CancellationToken))
                .AssertSuccess<PaginatedResponse<AdminActivityApplicationResponse>>();
            Assert.Equal(2, byActor.TotalItemCount);
        }

        [Fact]
        public async Task GetAdminOverview_CountsActiveContentAndLimitsRecentActivity()
        {
            var owner = TestEntities.User(1, "owner");
            await SeedAsync(
                owner,
                TestEntities.Track(owner, "Active"),
                TestEntities.Track(owner, "Removing", lifeCycleStatus: LifeCycleStatus.Removing),
                TestEntities.PlayList(owner.Id),
                TestEntities.Album(owner.Id),
                Activity(owner.Id, "First", "Reason", TestClock.Now.AddHours(-3)),
                Activity(owner.Id, "Second", "Reason", TestClock.Now.AddHours(-2)),
                Activity(owner.Id, "Third", "Reason", TestClock.Now.AddHours(-1)));

            var result = await new GetAdminOverviewQueryHandler(Database).Handle(
                new GetAdminOverviewQuery(2),
                TestContext.Current.CancellationToken);

            var overview = result.AssertSuccess<AdminOverviewApplicationResponse>();
            Assert.Equal(1, overview.TrackCount);
            Assert.Equal(1, overview.PlayListCount);
            Assert.Equal(1, overview.AlbumCount);
            Assert.Equal(["Third", "Second"], overview.RecentActivity.Select(item => item.ResourceName));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(51)]
        public async Task GetAdminOverview_InvalidRecentActivityCount_ReturnsValidationFailed(int recentActivityCount)
        {
            var result = await new GetAdminOverviewQueryHandler(Database).Handle(
                new GetAdminOverviewQuery(recentActivityCount),
                TestContext.Current.CancellationToken);

            result.AssertError<ValidationFailed>();
        }

        [Fact]
        public async Task GetStorageUsage_NoMeasurement_ReturnsNotFound()
        {
            var result = await new GetStorageUsageQueryHandler(Database, new StorageUsageConfiguration()).Handle(
                new GetStorageUsageQuery(),
                TestContext.Current.CancellationToken);

            result.AssertError<NotFound>();
        }

        [Fact]
        public async Task GetStorageUsage_ReturnsTheLatestSnapshotWithTheConfiguredCapacity()
        {
            await SeedAsync(
                new StorageUsageSnapshot
                {
                    MeasuredAt = TestClock.Now.AddHours(-1),
                    AudioBytes = 1,
                    ImageBytes = 1,
                    MetadataBytes = 1
                },
                new StorageUsageSnapshot
                {
                    MeasuredAt = TestClock.Now,
                    AudioBytes = 600,
                    ImageBytes = 300,
                    MetadataBytes = 100
                });
            var configuration = new StorageUsageConfiguration { CapacityBytes = 5000 };

            var result = await new GetStorageUsageQueryHandler(Database, configuration).Handle(
                new GetStorageUsageQuery(),
                TestContext.Current.CancellationToken);

            var usage = result.AssertSuccess<StorageUsageApplicationResponse>();
            Assert.Equal(5000, usage.CapacityBytes);
            Assert.Equal(1000, usage.UsedBytes);
            Assert.Equal(600, usage.AudioBytes);
            Assert.Equal(300, usage.ImageBytes);
            Assert.Equal(100, usage.MetadataBytes);
            Assert.Equal(TestClock.Now, usage.MeasuredAt);
        }
    }
}
