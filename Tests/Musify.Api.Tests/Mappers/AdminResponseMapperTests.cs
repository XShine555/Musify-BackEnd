using Musify.Api.Mappers;
using Musify.Application.Administration.Responses;
using Musify.Application.Shared;
using Musify.Domain.ValueObjects;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Api.Tests.Mappers
{
    public sealed class AdminResponseMapperTests
    {
        const long LargeUserId = 9_007_199_254_740_993;

        [Fact]
        public void ToResponse_Track_MapsUserIdsToDecimalStrings()
        {
            var value = new AdminTrackApplicationResponse(
                Guid.NewGuid(), "Title", LargeUserId, "owner", [Genre.Pop], IsExplicit: true, 12.5, ProcessingStatus.Completed,
                LifeCycleStatus.Active, TestClock.Now, TestClock.Now, []);

            var response = AdminResponseMapper.ToResponse(value);

            Assert.Equal("9007199254740993", response.OwnerUserId);
            Assert.Equal(value.Id, response.Id);
            Assert.Equal([Genre.Pop], response.Tags);
            Assert.True(response.IsExplicit);
            Assert.Equal(12.5, response.Duration);
        }

        [Fact]
        public void ToResponse_CollectionTracks_KeepOrderAndMapOwnerIdsToDecimalStrings()
        {
            var first = new AdminCollectionTrackApplicationResponse(Guid.NewGuid(), "First", LargeUserId, "owner", 90);
            var second = new AdminCollectionTrackApplicationResponse(Guid.NewGuid(), "Second", 7, "other", 120);

            var response = AdminResponseMapper.ToResponse(new AdminCollectionTracksApplicationResponse([first, second]));

            Assert.Equal([first.Id, second.Id], response.Tracks.Select(track => track.Id));
            Assert.Equal("9007199254740993", response.Tracks[0].OwnerUserId);
            Assert.Equal(120, response.Tracks[1].Duration);
        }

        [Fact]
        public void ToResponse_PlayListAndAlbum_MapOwnerIdsToDecimalStrings()
        {
            var playList = AdminResponseMapper.ToResponse(new AdminPlayListApplicationResponse(
                Guid.NewGuid(), "Name", null, LargeUserId, "owner", PlaylistVisibility.Private, IsFeatured: true, 3,
                LifeCycleStatus.Active, TestClock.Now, TestClock.Now, []));
            var album = AdminResponseMapper.ToResponse(new AdminAlbumApplicationResponse(
                Guid.NewGuid(), "Title", null, 2020, LargeUserId, "owner", 4,
                LifeCycleStatus.Active, TestClock.Now, TestClock.Now));

            Assert.Equal("9007199254740993", playList.OwnerUserId);
            Assert.True(playList.IsFeatured);
            Assert.Equal(3, playList.TrackCount);
            Assert.Equal("9007199254740993", album.OwnerUserId);
            Assert.Equal(4, album.TrackCount);
        }

        [Fact]
        public void ToResponse_UserAndActivity_MapIdsToDecimalStrings()
        {
            var user = AdminResponseMapper.ToResponse(new AdminUserApplicationResponse(
                LargeUserId, "name", null, null, null, UserRole.Administrator, TestClock.Now, TestClock.Now));
            var activity = AdminResponseMapper.ToResponse(new AdminActivityApplicationResponse(
                Guid.NewGuid(), LargeUserId, "actor", AdminResourceKind.Album, Guid.NewGuid(), "Resource",
                AdminChange.Deleted, "Reason", TestClock.Now));

            Assert.Equal("9007199254740993", user.Id);
            Assert.Equal(UserRole.Administrator, user.Role);
            Assert.Equal("9007199254740993", activity.ActorUserId);
            Assert.Equal(AdminChange.Deleted, activity.Change);
        }

        [Fact]
        public void ToResponse_OverviewAndStorage_KeepEveryValue()
        {
            var activity = new AdminActivityApplicationResponse(
                Guid.NewGuid(), 1, "actor", AdminResourceKind.Track, Guid.NewGuid(), "Resource",
                AdminChange.Updated, "Reason", TestClock.Now);

            var overview = AdminResponseMapper.ToResponse(new AdminOverviewApplicationResponse(5, 6, 7, [activity]));
            var storage = AdminResponseMapper.ToResponse(
                new StorageUsageApplicationResponse(1000, 600, 300, 200, 100, TestClock.Now, 3, 2, 1));

            Assert.Equal((5, 6, 7), (overview.TrackCount, overview.PlayListCount, overview.AlbumCount));
            Assert.Equal("Resource", Assert.Single(overview.RecentActivity).ResourceName);
            Assert.Equal((1000L, 600L, 300L, 200L, 100L), (
                storage.CapacityBytes, storage.UsedBytes, storage.AudioBytes, storage.ImageBytes, storage.MetadataBytes));
            Assert.Equal((3L, 2L, 1L), (storage.AudioFileCount, storage.ImageFileCount, storage.MetadataFileCount));
        }

        [Fact]
        public void ToResponse_Page_MapsItemsAndPagingFields()
        {
            var item = new AdminUserApplicationResponse(
                1, "name", null, null, null, UserRole.Listener, TestClock.Now, TestClock.Now);
            var page = new PaginatedResponse<AdminUserApplicationResponse>([item], 2, 10, 5, 41, true, true);

            var response = AdminResponseMapper.ToResponse(page);

            Assert.Equal("1", Assert.Single(response.Items).Id);
            Assert.Equal((2, 10, 5, 41), (response.PageNumber, response.PageSize, response.PageCount, response.TotalItemCount));
            Assert.True(response.HasNextPage);
            Assert.True(response.HasPreviousPage);
        }
    }
}
