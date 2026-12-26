using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.Tests.TestSupport;
using Musify.Application.Contracts;
using Musify.Application.PlayLists.Responses;
using Musify.Domain.ValueObjects;
using NSubstitute;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class PlayListEndpointsTests(ApiTestFixture fixture)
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

        async Task<PlayListResponse> CreatePlayListAsync(HttpClient client, string name, string? description)
        {
            var response = await client.PostAsJsonAsync(
                "/playlists",
                new CreatePlayListRequest(name, description, null, PlaylistVisibility.Private),
                TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<PlayListResponse>(_responseJsonOptions, TestContext.Current.CancellationToken))!;
        }

        async Task PublishPlayListAsync(HttpClient owner, PlayListResponse playList)
        {
            var response = await owner.PutAsJsonAsync(
                $"/playlists/{playList.Id}",
                new ChangePlayListRequest(playList.Name, null, PlaylistVisibility.Public),
                TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
        }

        static async Task<IReadOnlyCollection<Guid>> GetPlayListIdsOfUserAsync(HttpClient client, long userId, string query)
        {
            var page = await client.GetFromJsonAsync<PageResponse<PlayListResponse>>(
                $"/playlists/users/{userId}{query}", _responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(page);
            return page.Items.Select(item => item.Id).ToList();
        }

        async Task<Guid> CreatePictureIntentAsync(HttpClient client)
        {
            fixture.StorageService
                .GetUploadUrlAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
                .Returns("https://storage.musify.test/presigned-upload");
            fixture.StorageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("image/webp", 1024));

            var response = await client.PostAsJsonAsync(
                "/playlists/upload-picture",
                new RequestPlayListPictureUploadRequest("webp", "image/webp"),
                TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
            var upload = await response.Content.ReadFromJsonAsync<PlayListPictureUploadResponse>(TestContext.Current.CancellationToken);
            return upload!.IntentId;
        }

        [Fact]
        public async Task PutPlayList_Owner_ReplacesMetadataAndClearsDescription()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);
            var playList = await CreatePlayListAsync(client, "Original", "Original description");

            var response = await client.PutAsJsonAsync(
                $"/playlists/{playList.Id}",
                new ChangePlayListRequest("Changed", null, PlaylistVisibility.Public),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var changed = await response.Content.ReadFromJsonAsync<PlayListResponse>(_responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(changed);
            Assert.Equal("Changed", changed.Name);
            Assert.Null(changed.Description);
            Assert.Equal(PlaylistVisibility.Public, changed.Visibility);
        }

        [Fact]
        public async Task PutPlayList_BlankName_ReturnsValidationProblem()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);

            var response = await client.PutAsJsonAsync(
                $"/playlists/{Guid.NewGuid()}",
                new ChangePlayListRequest("", null, PlaylistVisibility.Private),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task PutPlayList_NotTheOwner_ReturnsForbidden()
        {
            var ownerId = await CreateUserAsync();
            var strangerId = await CreateUserAsync();
            var playList = await CreatePlayListAsync(fixture.CreateAuthenticatedClient(ownerId), "Owned", null);

            var response = await fixture.CreateAuthenticatedClient(strangerId).PutAsJsonAsync(
                $"/playlists/{playList.Id}",
                new ChangePlayListRequest("Hijacked", null, PlaylistVisibility.Private),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task PatchPlayListImage_OwnerWithValidIntent_ReturnsPlayList()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);
            var playList = await CreatePlayListAsync(client, "Cover Change", null);
            var intentId = await CreatePictureIntentAsync(client);

            var response = await client.PatchAsJsonAsync(
                $"/playlists/{playList.Id}/image",
                new ChangePlayListImageRequest(intentId),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var changed = await response.Content.ReadFromJsonAsync<PlayListResponse>(_responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(changed);
            Assert.Equal(playList.Id, changed.Id);
        }

        [Fact]
        public async Task PatchPlayListImage_NotTheOwner_ReturnsForbidden()
        {
            var ownerId = await CreateUserAsync();
            var strangerId = await CreateUserAsync();
            var playList = await CreatePlayListAsync(fixture.CreateAuthenticatedClient(ownerId), "Owned", null);
            var strangerClient = fixture.CreateAuthenticatedClient(strangerId);
            var intentId = await CreatePictureIntentAsync(strangerClient);

            var response = await strangerClient.PatchAsJsonAsync(
                $"/playlists/{playList.Id}/image",
                new ChangePlayListImageRequest(intentId),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task PatchPlayListImage_MissingPlayList_ReturnsNotFound()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);
            var intentId = await CreatePictureIntentAsync(client);

            var response = await client.PatchAsJsonAsync(
                $"/playlists/{Guid.NewGuid()}/image",
                new ChangePlayListImageRequest(intentId),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task PatchPlayListImage_EmptyIntent_ReturnsValidationProblem()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);

            var response = await client.PatchAsJsonAsync(
                $"/playlists/{Guid.NewGuid()}/image",
                new ChangePlayListImageRequest(Guid.Empty),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetPlayLists_Name_FindsThePublicPlayListsOfAnyUserWithTheirOwner()
        {
            var ownerId = await CreateUserAsync();
            var owner = fixture.CreateAuthenticatedClient(ownerId);
            var name = $"search-{ownerId}";
            var published = await CreatePlayListAsync(owner, name, null);
            await CreatePlayListAsync(owner, $"{name}-hidden", null);
            await PublishPlayListAsync(owner, published);

            var page = await fixture.CreateAnonymousClient().GetFromJsonAsync<PageResponse<PlayListResponse>>(
                $"/playlists?name={name}", _responseJsonOptions, TestContext.Current.CancellationToken);

            Assert.NotNull(page);
            var found = Assert.Single(page.Items);
            Assert.Equal(published.Id, found.Id);
            Assert.Equal(ownerId.ToString(CultureInfo.InvariantCulture), found.OwnerUserId);
            Assert.Equal($"user-{ownerId}", found.OwnerName);
        }

        [Theory]
        [InlineData("")]
        [InlineData("?onlyPublic=false")]
        public async Task GetPlayListsByUserId_PrivatePlayLists_AreReturnedOnlyToTheirOwner(string query)
        {
            var ownerId = await CreateUserAsync();
            var owner = fixture.CreateAuthenticatedClient(ownerId);
            var stranger = fixture.CreateAuthenticatedClient(await CreateUserAsync());
            var hidden = await CreatePlayListAsync(owner, "Hidden", null);
            var published = await CreatePlayListAsync(owner, "Published", null);
            await PublishPlayListAsync(owner, published);

            var seenByOwner = await GetPlayListIdsOfUserAsync(owner, ownerId, query);
            var seenByStranger = await GetPlayListIdsOfUserAsync(stranger, ownerId, query);
            var seenByVisitor = await GetPlayListIdsOfUserAsync(fixture.CreateAnonymousClient(), ownerId, query);

            Assert.Equal([hidden.Id, published.Id], seenByOwner);
            Assert.Equal([published.Id], seenByStranger);
            Assert.Equal([published.Id], seenByVisitor);
        }

        [Fact]
        public async Task GetPlayListsByUserId_OwnerAsksForThePublicOnes_LeavesThePrivateOnesOut()
        {
            var ownerId = await CreateUserAsync();
            var owner = fixture.CreateAuthenticatedClient(ownerId);
            await CreatePlayListAsync(owner, "Hidden", null);

            Assert.Empty(await GetPlayListIdsOfUserAsync(owner, ownerId, "?onlyPublic=true"));
        }
    }
}
