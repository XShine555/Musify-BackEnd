using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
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
    [Collection(ApiCollection.Name) ]
    public sealed class TrackEndpointsTests(ApiTestFixture fixture)
    {
        private static readonly JsonSerializerOptions ResponseJsonOptions = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

        private async Task<long> CreateUserAsync()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            var response = await fixture.CreateAnonymousClient()
                .PostAsJsonAsync("/users", new CreateUserRequest(userId, $"user-{userId}", null, null));
            response.EnsureSuccessStatusCode();
            return userId;
        }

        private async Task<TrackApplicationResponse> CreateTrackAsync(HttpClient client)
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
            return (await createResponse.Content.ReadFromJsonAsync<TrackApplicationResponse>(ResponseJsonOptions, TestContext.Current.CancellationToken))!;
        }

        [Fact]
        public async Task PutTrack_OwnerUpdatesTitleAndGenres()
        {
            var userId = await CreateUserAsync();
            var client = fixture.CreateAuthenticatedClient(userId);
            var track = await CreateTrackAsync(client);

            var response = await client.PutAsJsonAsync(
                $"/tracks/{track.Id}",
                new UpdateTrackRequest("Updated Title", [Genre.Rock, Genre.Indie], null),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var updated = await response.Content.ReadFromJsonAsync<TrackApplicationResponse>(ResponseJsonOptions, TestContext.Current.CancellationToken);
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
                new UpdateTrackRequest("Hijacked Title", [Genre.Rock], null),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task PutTrack_AnonymousRequestReturnsUnauthorized()
        {
            var response = await fixture.CreateAnonymousClient().PutAsJsonAsync(
                $"/tracks/{Guid.NewGuid()}",
                new UpdateTrackRequest("Title", [Genre.Rock], null),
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
                new UpdateTrackRequest("", [Genre.Rock], null),
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }
}
