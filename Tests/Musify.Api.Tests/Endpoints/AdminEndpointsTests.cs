using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.DataTransferObjects.Administration;
using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class AdminEndpointsTests(ApiTestFixture fixture)
    {
        static readonly JsonSerializerOptions _responseJsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        async Task<long> CreateUserAsync()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            await fixture.CreateUserAsync(userId, $"user-{userId}", TestContext.Current.CancellationToken);
            return userId;
        }

        async Task<Guid> CreatePlayListAsync(HttpClient client)
        {
            var response = await client.PostAsJsonAsync(
                "/playlists",
                new CreatePlayListRequest("Private List", null, null, PlaylistVisibility.Private),
                TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
            var created = await response.Content.ReadFromJsonAsync<JsonElement>(
                _responseJsonOptions, TestContext.Current.CancellationToken);
            return created.GetProperty("id").GetGuid();
        }

        [Theory]
        [InlineData("/admin/overview")]
        [InlineData("/admin/tracks")]
        [InlineData("/admin/playlists")]
        [InlineData("/admin/albums")]
        [InlineData("/admin/users")]
        [InlineData("/admin/activity")]
        [InlineData("/admin/storage")]
        [InlineData("/admin/playlists/00000000-0000-0000-0000-000000000001/tracks")]
        [InlineData("/admin/albums/00000000-0000-0000-0000-000000000001/tracks")]
        public async Task Get_AnonymousRequestReturnsUnauthorized(string path)
        {
            using var response = await fixture.CreateAnonymousClient()
                .GetAsync(path, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Theory]
        [InlineData("/admin/overview")]
        [InlineData("/admin/tracks")]
        [InlineData("/admin/playlists")]
        [InlineData("/admin/albums")]
        [InlineData("/admin/users")]
        [InlineData("/admin/activity")]
        [InlineData("/admin/storage")]
        [InlineData("/admin/playlists/00000000-0000-0000-0000-000000000001/tracks")]
        [InlineData("/admin/albums/00000000-0000-0000-0000-000000000001/tracks")]
        public async Task Get_NonAdministratorReturnsForbidden(string path)
        {
            var userId = await CreateUserAsync();

            using var response = await fixture.CreateAuthenticatedClient(userId)
                .GetAsync(path, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Mutations_NonAdministratorReturnForbidden()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);
            var id = Guid.NewGuid();

            var change = await client.PutAsJsonAsync(
                $"/admin/tracks/{id}",
                new AdminChangeTrackRequest(1, "Title", [Genre.Pop], "Reason"),
                TestContext.Current.CancellationToken);
            var deletion = await client.PostAsJsonAsync(
                $"/admin/albums/{id}/deletion",
                new AdminDeletionRequest("Reason"),
                TestContext.Current.CancellationToken);

            var cover = await client.PatchAsJsonAsync(
                $"/admin/albums/{id}/image",
                new AdminChangeImageRequest(Guid.NewGuid(), "Reason"),
                TestContext.Current.CancellationToken);
            var featured = await client.PutAsJsonAsync(
                $"/admin/playlists/{id}/featured",
                new AdminFeaturePlayListRequest(IsFeatured: true, "Reason"),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, cover.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, featured.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, change.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, deletion.StatusCode);
        }

        static async Task<AdminOverviewResponse> GetOverviewAsync(HttpClient administrator)
        {
            var overview = await administrator.GetFromJsonAsync<AdminOverviewResponse>(
                "/admin/overview?recentActivityCount=1", _responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(overview);
            return overview;
        }

        async Task SeedTrackAndAlbumAsync(long ownerId)
        {
            await using var scope = fixture.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var owner = await database.Users.SingleAsync(user => user.Id == ownerId, TestContext.Current.CancellationToken);
            database.Tracks.Add(new Track { Title = "Track", NormalizedTitle = "TRACK", OwnerUserId = ownerId, Owner = owner });
            database.Albums.Add(new Album { Title = "Album", NormalizedTitle = "ALBUM", OwnerUserId = ownerId, Owner = owner });
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        [Fact]
        public async Task GetOverview_AdministratorGetsTotalsAndTheRequestedActivity()
        {
            var ownerId = await CreateUserAsync();
            var administrator = fixture.CreateAdministratorClient(await CreateUserAsync());
            var before = await GetOverviewAsync(administrator);

            await SeedTrackAndAlbumAsync(ownerId);
            await CreatePlayListAsync(fixture.CreateAuthenticatedClient(ownerId));
            var deletedPlayListId = await CreatePlayListAsync(fixture.CreateAuthenticatedClient(ownerId));
            var deletion = await administrator.PostAsJsonAsync(
                $"/admin/playlists/{deletedPlayListId}/deletion",
                new AdminDeletionRequest("Reason"),
                TestContext.Current.CancellationToken);
            deletion.EnsureSuccessStatusCode();
            var after = await GetOverviewAsync(administrator);

            Assert.Equal(before.TrackCount + 1, after.TrackCount);
            Assert.Equal(before.AlbumCount + 1, after.AlbumCount);
            Assert.Equal(before.PlayListCount + 1, after.PlayListCount);
            Assert.Equal(deletedPlayListId, Assert.Single(after.RecentActivity).ResourceId);
        }

        [Fact]
        public async Task GetOverview_InvalidRecentActivityCountReturnsBadRequest()
        {
            var administratorId = await CreateUserAsync();

            using var response = await fixture.CreateAdministratorClient(administratorId)
                .GetAsync("/admin/overview?recentActivityCount=0", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetUsers_AdministratorSeesUsersWithRoles()
        {
            var administratorId = await CreateUserAsync();

            using var response = await fixture.CreateAdministratorClient(administratorId)
                .GetAsync($"/admin/users?search=user-{administratorId}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = await response.Content.ReadFromJsonAsync<PageResponse<AdminUserResponse>>(
                _responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(page);
            var user = Assert.Single(page.Items);
            Assert.Equal(administratorId.ToString(System.Globalization.CultureInfo.InvariantCulture), user.Id);
            Assert.Equal(UserRole.Unknown, user.Role);
        }

        [Fact]
        public async Task GetStorage_WithoutMeasurementReturnsNotFound()
        {
            var administratorId = await CreateUserAsync();

            using var response = await fixture.CreateAdministratorClient(administratorId)
                .GetAsync("/admin/storage", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task GetPlayLists_AdministratorSeesPrivatePlayListsOfOtherUsers()
        {
            var ownerId = await CreateUserAsync();
            var administratorId = await CreateUserAsync();
            var playListId = await CreatePlayListAsync(fixture.CreateAuthenticatedClient(ownerId));

            using var response = await fixture.CreateAdministratorClient(administratorId)
                .GetAsync("/admin/playlists?search=private%20list&pageSize=100", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = await response.Content.ReadFromJsonAsync<PageResponse<AdminPlayListResponse>>(
                _responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(page);
            var playList = Assert.Single(page.Items, item => item.Id == playListId);
            Assert.Equal(PlaylistVisibility.Private, playList.Visibility);
        }

        [Fact]
        public async Task PutPlayList_AdministratorTransfersOwnershipAndTheChangeIsLogged()
        {
            var ownerId = await CreateUserAsync();
            var newOwnerId = await CreateUserAsync();
            var administratorId = await CreateUserAsync();
            var playListId = await CreatePlayListAsync(fixture.CreateAuthenticatedClient(ownerId));
            var administrator = fixture.CreateAdministratorClient(administratorId);

            var response = await administrator.PutAsJsonAsync(
                $"/admin/playlists/{playListId}",
                new AdminChangePlayListRequest(
                    newOwnerId, "Renamed", "Edited by an administrator", PlaylistVisibility.Public, [], "Moderation"),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var changed = await response.Content.ReadFromJsonAsync<AdminPlayListResponse>(
                _responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(changed);
            Assert.Equal(newOwnerId.ToString(System.Globalization.CultureInfo.InvariantCulture), changed.OwnerUserId);
            Assert.Equal("Renamed", changed.Name);

            using var activityResponse = await administrator.GetAsync(
                "/admin/activity?search=renamed&pageSize=100", TestContext.Current.CancellationToken);
            var activity = await activityResponse.Content.ReadFromJsonAsync<PageResponse<AdminActivityResponse>>(
                _responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(activity);
            Assert.Contains(activity.Items, item => item.ResourceId == playListId && item.Change == AdminChange.OwnerTransferred);
            Assert.Contains(activity.Items, item => item.ResourceId == playListId && item.Change == AdminChange.Updated);
        }

        [Fact]
        public async Task PutPlayList_AcceptsTheOwnerIdAsADecimalString()
        {
            var ownerId = await CreateUserAsync();
            var administratorId = await CreateUserAsync();
            var playListId = await CreatePlayListAsync(fixture.CreateAuthenticatedClient(ownerId));

            var response = await fixture.CreateAdministratorClient(administratorId).PutAsJsonAsync(
                $"/admin/playlists/{playListId}",
                new
                {
                    ownerUserId = ownerId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    name = "Name",
                    description = (string?)null,
                    visibility = "Public",
                    trackIds = Array.Empty<Guid>(),
                    reason = "Reason"
                },
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task PutPlayList_BlankReasonReturnsBadRequest()
        {
            var administratorId = await CreateUserAsync();

            var response = await fixture.CreateAdministratorClient(administratorId).PutAsJsonAsync(
                $"/admin/playlists/{Guid.NewGuid()}",
                new AdminChangePlayListRequest(administratorId, "Name", null, PlaylistVisibility.Private, [], ""),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task PutTrack_UnknownTrackReturnsNotFound()
        {
            var administratorId = await CreateUserAsync();

            var response = await fixture.CreateAdministratorClient(administratorId).PutAsJsonAsync(
                $"/admin/tracks/{Guid.NewGuid()}",
                new AdminChangeTrackRequest(1, "Title", [Genre.Pop], "Reason"),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task GetPlayListTracks_AdministratorReadsAPrivatePlayListOfAnotherUser()
        {
            var ownerId = await CreateUserAsync();
            var administratorId = await CreateUserAsync();
            var playListId = await CreatePlayListAsync(fixture.CreateAuthenticatedClient(ownerId));

            using var response = await fixture.CreateAdministratorClient(administratorId)
                .GetAsync($"/admin/playlists/{playListId}/tracks", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var tracks = await response.Content.ReadFromJsonAsync<AdminCollectionTracksResponse>(
                _responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(tracks);
            Assert.Empty(tracks.Tracks);
        }

        [Theory]
        [InlineData("playlists")]
        [InlineData("albums")]
        public async Task GetCollectionTracks_UnknownCollectionReturnsNotFound(string collection)
        {
            var administratorId = await CreateUserAsync();

            using var response = await fixture.CreateAdministratorClient(administratorId)
                .GetAsync($"/admin/{collection}/{Guid.NewGuid()}/tracks", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task PostPlayListDeletion_AdministratorDeletesAndTheDeletionIsLogged()
        {
            var ownerId = await CreateUserAsync();
            var administratorId = await CreateUserAsync();
            var playListId = await CreatePlayListAsync(fixture.CreateAuthenticatedClient(ownerId));
            var administrator = fixture.CreateAdministratorClient(administratorId);

            var response = await administrator.PostAsJsonAsync(
                $"/admin/playlists/{playListId}/deletion",
                new AdminDeletionRequest("Abusive content"),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

            var repeated = await administrator.PostAsJsonAsync(
                $"/admin/playlists/{playListId}/deletion",
                new AdminDeletionRequest("Abusive content"),
                TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);

            using var activityResponse = await administrator.GetAsync(
                "/admin/activity?search=abusive&pageSize=100", TestContext.Current.CancellationToken);
            var activity = await activityResponse.Content.ReadFromJsonAsync<PageResponse<AdminActivityResponse>>(
                _responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(activity);
            Assert.Contains(activity.Items, item => item.ResourceId == playListId && item.Change == AdminChange.Deleted);
        }

        [Fact]
        public async Task PostAlbumDeletion_UnknownAlbumReturnsNotFoundAndBlankReasonReturnsBadRequest()
        {
            var administratorId = await CreateUserAsync();
            var administrator = fixture.CreateAdministratorClient(administratorId);

            var notFound = await administrator.PostAsJsonAsync(
                $"/admin/albums/{Guid.NewGuid()}/deletion",
                new AdminDeletionRequest("Reason"),
                TestContext.Current.CancellationToken);
            var invalid = await administrator.PostAsJsonAsync(
                $"/admin/albums/{Guid.NewGuid()}/deletion",
                new AdminDeletionRequest(""),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        [Fact]
        public async Task PutFeaturedPlayList_AdministratorChoosesThePlayListOfHome()
        {
            var ownerId = await CreateUserAsync();
            var administratorId = await CreateUserAsync();
            var playListId = await CreatePlayListAsync(fixture.CreateAuthenticatedClient(ownerId));
            var administrator = fixture.CreateAdministratorClient(administratorId);
            var anonymous = fixture.CreateAnonymousClient();

            var privateChoice = await SetFeaturedAsync(administrator, playListId, isFeatured: true);
            Assert.Equal(HttpStatusCode.BadRequest, privateChoice.StatusCode);

            var publication = await administrator.PutAsJsonAsync(
                $"/admin/playlists/{playListId}",
                new AdminChangePlayListRequest(ownerId, "Featured", null, PlaylistVisibility.Public, [], "Reason"),
                TestContext.Current.CancellationToken);
            publication.EnsureSuccessStatusCode();
            var choice = await SetFeaturedAsync(administrator, playListId, isFeatured: true);
            Assert.Equal(HttpStatusCode.NoContent, choice.StatusCode);

            var featured = await anonymous.GetFromJsonAsync<FeaturedPlayListResponse>(
                "/playlists/featured", _responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.Equal(playListId, featured?.PlayList.Id);

            var removal = await SetFeaturedAsync(administrator, playListId, isFeatured: false);
            Assert.Equal(HttpStatusCode.NoContent, removal.StatusCode);
            using var missing = await anonymous.GetAsync("/playlists/featured", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }

        static Task<HttpResponseMessage> SetFeaturedAsync(HttpClient administrator, Guid playListId, bool isFeatured) =>
            administrator.PutAsJsonAsync(
                $"/admin/playlists/{playListId}/featured",
                new AdminFeaturePlayListRequest(isFeatured, "Reason"),
                TestContext.Current.CancellationToken);

        [Theory]
        [InlineData("tracks")]
        [InlineData("playlists")]
        [InlineData("albums")]
        public async Task PatchImage_UnknownResourceReturnsNotFoundAndMissingIntentReturnsBadRequest(string resource)
        {
            var administratorId = await CreateUserAsync();
            var administrator = fixture.CreateAdministratorClient(administratorId);

            var notFound = await administrator.PatchAsJsonAsync(
                $"/admin/{resource}/{Guid.NewGuid()}/image",
                new AdminChangeImageRequest(Guid.NewGuid(), "Reason"),
                TestContext.Current.CancellationToken);
            var invalid = await administrator.PatchAsJsonAsync(
                $"/admin/{resource}/{Guid.NewGuid()}/image",
                new AdminChangeImageRequest(Guid.Empty, "Reason"),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }
}
