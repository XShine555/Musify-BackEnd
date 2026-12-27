using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Musify.Api.Tests.TestSupport;
using Musify.Domain.Entities.Mixes;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class MixEndpointsTests(ApiTestFixture fixture)
    {
        readonly long _userId = Random.Shared.NextInt64(1, long.MaxValue);

        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task<Guid> SeedMixAsync(int trackCount)
        {
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var user = new User { Id = _userId, Name = "mix-owner", NormalizedName = "MIX-OWNER" };
            var mix = new Mix { UserId = _userId, Kind = MixKind.Daily, Title = "Tu mezcla diaria", Subtitle = "Subtitle" };
            database.AddRange(user, mix);

            for (var position = 0; position < trackCount; position++)
            {
                var track = new Track
                {
                    Title = $"Track {position}",
                    NormalizedTitle = $"TRACK {position}",
                    OwnerUserId = _userId,
                    Owner = user
                };
                database.AddRange(track, new MixItem { MixId = mix.Id, TrackId = track.Id, Position = position });
            }

            await database.SaveChangesAsync(Token);
            return mix.Id;
        }

        [Fact]
        public async Task GetMixes_ReturnsTheKindNextToTheTextAndFourTracksForTheCover()
        {
            var mixId = await SeedMixAsync(trackCount: 6);

            var mixes = await fixture.CreateAuthenticatedClient(_userId).GetFromJsonAsync<JsonElement>("/mixes", Token);

            var mix = Assert.Single(mixes.EnumerateArray());
            Assert.Equal(mixId, mix.GetProperty("id").GetGuid());
            Assert.Equal("Daily", mix.GetProperty("kind").GetString());
            Assert.Equal("Tu mezcla diaria", mix.GetProperty("title").GetString());
            Assert.Equal("Subtitle", mix.GetProperty("subtitle").GetString());
            Assert.Equal(6, mix.GetProperty("itemCount").GetInt32());
            Assert.Equal(
                ["Track 0", "Track 1", "Track 2", "Track 3"],
                mix.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("title").GetString()));
        }

        [Fact]
        public async Task GetMixById_ReturnsTheKindAndEveryTrack()
        {
            var mixId = await SeedMixAsync(trackCount: 6);

            using var response = await fixture.CreateAuthenticatedClient(_userId).GetAsync($"/mixes/{mixId}", Token);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var mix = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal("Daily", mix.GetProperty("kind").GetString());
            Assert.Equal(6, mix.GetProperty("items").GetArrayLength());
        }

        [Fact]
        public async Task OpenApi_DescribesTheKindAsItsOwnRequiredEnum()
        {
            using var scope = fixture.Services.CreateScope();
            var provider = scope.ServiceProvider.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
            var openApi = await provider.GetOpenApiDocumentAsync(Token);
            using var document = JsonDocument.Parse(await openApi.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1, Token));

            var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
            Assert.Equal(
                ["Discovery", "Daily"],
                schemas.GetProperty("MixKind").GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
            var response = schemas.GetProperty("MixApplicationResponse");
            Assert.Contains("kind", response.GetProperty("required").EnumerateArray().Select(name => name.GetString()));
            Assert.Equal(
                "#/components/schemas/MixKind",
                response.GetProperty("properties").GetProperty("kind").GetProperty("$ref").GetString());
        }
    }
}
