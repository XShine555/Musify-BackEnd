using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Musify.Api.DataTransferObjects.Shared;
using Musify.Api.DataTransferObjects.Tracks;
using Musify.Api.DataTransferObjects.Users;
using Musify.Api.Tests.TestSupport;
using Musify.Application.Contracts;
using Musify.Application.Tracks.Responses;
using Musify.Domain.ValueObjects;
using NSubstitute;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class TrackEndpointsTests(ApiTestFixture fixture)
    {
        static readonly JsonSerializerOptions _responseJsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        async Task<long> CreateUserAsync()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            var response = await fixture.CreateAnonymousClient()
                .PostAsJsonAsync("/users", new CreateUserRequest(userId, $"user-{userId}", null, null));
            response.EnsureSuccessStatusCode();
            return userId;
        }

        async Task<TrackApplicationResponse> CreateTrackAsync(HttpClient client)
        {
            fixture.StorageService
                .GetUploadUrlAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
                .Returns("https://storage.musify.test/presigned-upload");
            fixture.StorageService
                .HeadObjectAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new ObjectMetaData("application/octet-stream", 1024));

            var uploadResponse = await client.PostAsJsonAsync(
                "/tracks/upload-urls",
                new RequestTrackUploadUrlsRequest("webp", "image/webp", "mp3", "audio/mpeg"),
                TestContext.Current.CancellationToken);
            uploadResponse.EnsureSuccessStatusCode();
            var upload = await uploadResponse.Content.ReadFromJsonAsync<TrackUploadUrlsResponse>(TestContext.Current.CancellationToken);

            var createResponse = await client.PostAsJsonAsync(
                "/tracks",
                new CreateTrackRequest("Original Title", upload!.PictureIntentId, upload.AudioIntentId, [Genre.Pop]),
                TestContext.Current.CancellationToken);
            createResponse.EnsureSuccessStatusCode();
            return (await createResponse.Content.ReadFromJsonAsync<TrackApplicationResponse>(_responseJsonOptions, TestContext.Current.CancellationToken))!;
        }

        [Fact]
        public async Task GetUserTracks_AcceptsOptionalFilters()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);
            var track = await CreateTrackAsync(client);
            var path = $"/tracks/users/{userId}?search=original&genre=Pop&audioStatus={track.AudioStatus}";
            using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

            response.EnsureSuccessStatusCode();
            var page = await response.Content.ReadFromJsonAsync<PageResponse<TrackResponse>>(
                _responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(page);
            Assert.Equal(1, page.TotalItemCount);
            Assert.Equal(track.Id, Assert.Single(page.Items).Id);
        }

        [Theory]
        [InlineData("genre=99999")]
        [InlineData("audioStatus=99999")]
        public async Task GetUserTracks_RejectsUndefinedFilterValues(string filter)
        {
            using var response = await fixture.CreateAnonymousClient()
                .GetAsync($"/tracks/users/1?{filter}", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task PutTrack_OwnerUpdatesTitleAndGenres()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);
            var track = await CreateTrackAsync(client);

            var response = await client.PutAsJsonAsync(
                $"/tracks/{track.Id}",
                new ChangeTrackRequest("Updated Title", [Genre.Rock, Genre.Indie]),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var updated = await response.Content.ReadFromJsonAsync<TrackApplicationResponse>(_responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(updated);
            Assert.Equal("Updated Title", updated.Title);
            Assert.Equal([Genre.Rock, Genre.Indie], updated.Tags);
        }

        [Fact]
        public async Task PutTrack_NonOwnerCannotEditTrack()
        {
            var ownerId = await CreateUserAsync();
            var strangerId = await CreateUserAsync();
            var track = await CreateTrackAsync(fixture.CreateAuthenticatedClient(ownerId));

            var response = await fixture.CreateAuthenticatedClient(strangerId).PutAsJsonAsync(
                $"/tracks/{track.Id}",
                new ChangeTrackRequest("Hijacked Title", [Genre.Rock]),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task PutTrack_AnonymousRequestReturnsUnauthorized()
        {
            var response = await fixture.CreateAnonymousClient().PutAsJsonAsync(
                $"/tracks/{Guid.NewGuid()}",
                new ChangeTrackRequest("Title", [Genre.Rock]),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task PutTrack_BlankTitleReturnsValidationProblem()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);

            var response = await client.PutAsJsonAsync(
                $"/tracks/{Guid.NewGuid()}",
                new ChangeTrackRequest("", [Genre.Rock]),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task PutTrack_MissingTagsReturnsValidationProblem()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);

            var response = await client.PutAsJsonAsync(
                $"/tracks/{Guid.NewGuid()}",
                new { Title = "Title" },
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        async Task<Guid> CreateTrackPictureIntentAsync(HttpClient client)
        {
            var response = await client.PostAsJsonAsync(
                "/tracks/upload-picture",
                new RequestTrackPictureUploadRequest("webp", "image/webp", null),
                TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
            var upload = await response.Content.ReadFromJsonAsync<TrackPictureUploadResponse>(TestContext.Current.CancellationToken);
            return upload!.IntentId;
        }

        [Fact]
        public async Task PatchTrackImage_OwnerWithValidIntentReturnsTrack()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);
            var track = await CreateTrackAsync(client);
            var intentId = await CreateTrackPictureIntentAsync(client);

            var response = await client.PatchAsJsonAsync(
                $"/tracks/{track.Id}/image",
                new ChangeTrackImageRequest(intentId),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var changed = await response.Content.ReadFromJsonAsync<TrackApplicationResponse>(_responseJsonOptions, TestContext.Current.CancellationToken);
            Assert.NotNull(changed);
            Assert.Equal(track.Id, changed.Id);
        }

        [Fact]
        public async Task PatchTrackImage_NonOwnerReturnsForbidden()
        {
            var ownerId = await CreateUserAsync();
            var strangerId = await CreateUserAsync();
            var track = await CreateTrackAsync(fixture.CreateAuthenticatedClient(ownerId));
            var strangerClient = fixture.CreateAuthenticatedClient(strangerId);
            var intentId = await CreateTrackPictureIntentAsync(strangerClient);

            var response = await strangerClient.PatchAsJsonAsync(
                $"/tracks/{track.Id}/image",
                new ChangeTrackImageRequest(intentId),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task PatchTrackImage_MissingTrackReturnsNotFound()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);
            var intentId = await CreateTrackPictureIntentAsync(client);

            var response = await client.PatchAsJsonAsync(
                $"/tracks/{Guid.NewGuid()}/image",
                new ChangeTrackImageRequest(intentId),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task PatchTrackImage_EmptyIntentReturnsValidationProblem()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);

            var response = await client.PatchAsJsonAsync(
                $"/tracks/{Guid.NewGuid()}/image",
                new ChangeTrackImageRequest(Guid.Empty),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task PatchTrackImage_AnonymousRequestReturnsUnauthorized()
        {
            var response = await fixture.CreateAnonymousClient().PatchAsJsonAsync(
                $"/tracks/{Guid.NewGuid()}/image",
                new ChangeTrackImageRequest(Guid.NewGuid()),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }
}
