using System.Globalization;
using System.Text.Json;
using Musify.Api.Mappers;
using Musify.Api.PlayBack;
using Musify.Application.Albums.Responses;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Responses;
using Musify.Application.Shared;
using Musify.Application.Tracks.Responses;
using Musify.Application.Users.Responses;
using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Api.Tests.Serialization
{
    public sealed class UserIdResponseTests
    {
        static readonly DateTime _timestamp = new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc);

        static TrackApplicationResponse Track(long ownerId) => new TrackApplicationResponse(
            Guid.NewGuid(), "Track", "Artist", ProcessingStatus.Completed, 120, 7,
            _timestamp, _timestamp, ownerId, [], IsExplicit: false, CoAuthors: [], Role: ResourceRole.None, Albums: []);

        static AlbumApplicationResponse Album(long ownerId) => new AlbumApplicationResponse(
            Guid.NewGuid(), "Album", null, null, ownerId, "owner", 1, null, null, null, _timestamp, _timestamp, []);

        static void AssertId(JsonElement value, string field, long expected)
        {
            var id = value.GetProperty(field);
            Assert.Equal(JsonValueKind.String, id.ValueKind);
            Assert.Equal(expected.ToString(CultureInfo.InvariantCulture), id.GetString());
        }

        [Theory]
        [InlineData(9007199254740993L)]
        [InlineData(long.MaxValue)]
        public void ResponseDtos_PreserveFullUserIdPrecisionAsStrings(long userId)
        {
            var user = new UserApplicationResponse(userId, "User", null, null, null, _timestamp, _timestamp);
            var profile = new UserProfileResponse(userId, "User", null, null, null, _timestamp, 3, 4, IsFollowing: false, CanViewFollowers: true);
            var summary = new UserSummaryResponse(userId, "User", null, null, null, FollowersCount: 0, IsFollowedByViewer: false);
            var track = Track(userId);
            var album = Album(userId);
            var snapshot = new PlayBackSnapShot(1, new PlayBackState(), [new QueueTrack(track.Id, track.Title, "Artist", userId, 120)], ContextTitle: null);

            Assert.Equal(userId, snapshot.Tracks[0].ArtistUserId);
            AssertId(JsonSerializer.SerializeToElement(UserResponseMapper.ToResponse(user), JsonSerializerOptions.Web), "id", userId);
            AssertId(JsonSerializer.SerializeToElement(UserResponseMapper.ToResponse(summary), JsonSerializerOptions.Web), "id", userId);
            AssertId(JsonSerializer.SerializeToElement(UserResponseMapper.ToResponse(profile), JsonSerializerOptions.Web), "id", userId);
            AssertId(JsonSerializer.SerializeToElement(TrackResponseMapper.ToResponse(track), JsonSerializerOptions.Web), "ownerUserId", userId);
            AssertId(JsonSerializer.SerializeToElement(AlbumResponseMapper.ToResponse(album), JsonSerializerOptions.Web), "ownerUserId", userId);
            AssertId(JsonSerializer.SerializeToElement(PlayBackResponseMapper.ToResponse(snapshot), JsonSerializerOptions.Web).GetProperty("tracks")[0], "artistUserId", userId);
        }

        [Theory]
        [InlineData(9007199254740993L)]
        [InlineData(long.MaxValue)]
        public void NestedSearchAndPages_MapIdsAndKeepNumericPagination(long userId)
        {
            var track = Track(userId);
            var album = Album(userId);
            var tracks = new TracksSearchResponse([new TrackSearchItemResponse(track)], 2, 25, 4, 90, HasPreviousPage: true, HasNextPage: true);
            var albums = new AlbumsSearchResponse([new AlbumSearchItemResponse(album)], 2, 25, 4, 90, HasPreviousPage: true, HasNextPage: true);
            var page = new PaginatedResponse<TrackApplicationResponse>([track], 2, 25, 4, 90, HasNextPage: true, HasPreviousPage: true);
            var users = new PaginatedResponse<UserSummaryResponse>([
                new UserSummaryResponse(userId, "User", null, null, null, FollowersCount: 0, IsFollowedByViewer: true)], 2, 25, 4, 90, HasNextPage: true, HasPreviousPage: true);
            var trackJson = JsonSerializer.SerializeToElement(TrackResponseMapper.ToResponse(tracks), JsonSerializerOptions.Web);
            var albumJson = JsonSerializer.SerializeToElement(AlbumResponseMapper.ToResponse(albums), JsonSerializerOptions.Web);
            var pageJson = JsonSerializer.SerializeToElement(TrackResponseMapper.ToResponse(page), JsonSerializerOptions.Web);
            var userJson = JsonSerializer.SerializeToElement(UserResponseMapper.ToResponse(users), JsonSerializerOptions.Web);

            AssertId(trackJson.GetProperty("items")[0].GetProperty("track"), "ownerUserId", userId);
            AssertId(albumJson.GetProperty("items")[0].GetProperty("album"), "ownerUserId", userId);
            AssertId(pageJson.GetProperty("items")[0], "ownerUserId", userId);
            AssertId(userJson.GetProperty("items")[0], "id", userId);
            Assert.Equal(2, pageJson.GetProperty("pageNumber").GetInt32());
            Assert.Equal(25, pageJson.GetProperty("pageSize").GetInt32());
            Assert.Equal(4, pageJson.GetProperty("pageCount").GetInt32());
            Assert.Equal(90, pageJson.GetProperty("totalItemCount").GetInt32());
            Assert.True(pageJson.GetProperty("hasNextPage").GetBoolean());
            Assert.True(pageJson.GetProperty("hasPreviousPage").GetBoolean());
        }
    }
}
