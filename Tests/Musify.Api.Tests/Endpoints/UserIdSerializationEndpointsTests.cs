using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Operations;
using Musify.Api.DataTransferObjects.PlayBack.Starts;
using Musify.Api.DataTransferObjects.Users;
using Musify.Api.Tests.TestSupport;
using Musify.Domain.Entities.Albums;
using Musify.Domain.Entities.Listening;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class UserIdSerializationEndpointsTests(ApiTestFixture fixture)
    {
        CancellationToken Token => TestContext.Current.CancellationToken;

        static void AssertId(JsonElement value, string name, string expected)
        {
            Assert.Equal(JsonValueKind.String, value.GetProperty(name).ValueKind);
            Assert.Equal(expected, value.GetProperty(name).GetString());
        }

        async Task<JsonElement> GetJsonAsync(HttpClient client, string path)
        {
            using var response = await client.GetAsync(path, Token);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        }

        [Theory]
        [InlineData(9007199254740993L)]
        [InlineData(long.MaxValue)]
        public async Task UserIds_RemainExactStringsAcrossDirectNestedAndPaginatedResponses(long userId)
        {
            var expected = userId.ToString(CultureInfo.InvariantCulture);
            var title = $"precision-{expected}";
            using var anonymous = fixture.CreateAnonymousClient();
            using var created = await anonymous.PostAsJsonAsync("/users", new CreateUserRequest(userId, title, null, null), Token);
            created.EnsureSuccessStatusCode();
            AssertId(await created.Content.ReadFromJsonAsync<JsonElement>(Token), "id", expected);
            Assert.Equal($"/users/{expected}", created.Headers.Location?.OriginalString);
            var otherId = Random.Shared.NextInt64(1, 9007199254740991L);
            using var otherResponse = await anonymous.PostAsJsonAsync("/users", new CreateUserRequest(otherId, $"other-{otherId}", null, null), Token);
            otherResponse.EnsureSuccessStatusCode();

            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var owner = await database.Users.SingleAsync(user => user.Id == userId, Token);
            var track = new Track
            {
                Title = title,
                NormalizedTitle = title.ToUpperInvariant(),
                OwnerUserId = userId,
                Owner = owner,
                DurationSeconds = 120,
                Audio = new TrackAudio { FolderName = "precision", TranscodeStatus = ProcessingStatus.Completed }
            };
            var album = new Album { Title = title, NormalizedTitle = title.ToUpperInvariant(), OwnerUserId = userId, Owner = owner };
            var playlist = new PlayList { Name = title, NormalizedName = title.ToUpperInvariant(), UserId = userId, User = owner, Visibility = PlaylistVisibility.Public };
            database.AddRange(track, album, playlist);
            database.AddRange(
                new UserHasTrack { UserId = userId, TrackId = track.Id },
                new AlbumHasTrack { AddedAt = DateTime.UtcNow, AlbumId = album.Id, TrackId = track.Id },
                new PlayListHasTrack { AddedAt = DateTime.UtcNow, PlayListId = playlist.Id, TrackId = track.Id, Position = 0 },
                new TrackLike { CreatedAt = DateTime.UtcNow, UserId = userId, TrackId = track.Id },
                new ListeningHistory { ListenedAt = DateTime.UtcNow, UserId = userId, TrackId = track.Id, IsCounted = true },
                new UserFollow { CreatedAt = DateTime.UtcNow, FollowerId = userId, FollowedId = otherId },
                new UserFollow { CreatedAt = DateTime.UtcNow, FollowerId = otherId, FollowedId = userId });
            await database.SaveChangesAsync(Token);
            using var client = fixture.CreateAuthenticatedClient(userId);
            using var other = fixture.CreateAuthenticatedClient(otherId);

            AssertId(await GetJsonAsync(client, $"/users/{expected}"), "id", expected);
            AssertId(await GetJsonAsync(client, $"/users/{expected}/profile"), "id", expected);
            AssertId((await GetJsonAsync(client, $"/users?usernameSearch={title}")).GetProperty("items")[0], "id", expected);
            AssertId((await GetJsonAsync(other, $"/users/{otherId}/followers")).GetProperty("items")[0], "id", expected);
            AssertId((await GetJsonAsync(other, $"/users/{otherId}/following")).GetProperty("items")[0], "id", expected);

            AssertId(await GetJsonAsync(client, $"/tracks/{track.Id}"), "ownerUserId", expected);
            AssertId((await GetJsonAsync(client, $"/tracks/users/{expected}")).GetProperty("items")[0], "ownerUserId", expected);
            AssertId((await GetJsonAsync(client, $"/tracks?name={title}")).GetProperty("items")[0].GetProperty("track"), "ownerUserId", expected);
            AssertId(await GetJsonAsync(client, $"/albums/{album.Id}"), "ownerUserId", expected);
            AssertId((await GetJsonAsync(client, $"/albums/users/{expected}")).GetProperty("items")[0], "ownerUserId", expected);
            AssertId((await GetJsonAsync(client, $"/albums?title={title}")).GetProperty("items")[0].GetProperty("album"), "ownerUserId", expected);
            AssertId((await GetJsonAsync(client, $"/albums/{album.Id}/tracks")).GetProperty("items")[0], "ownerUserId", expected);
            AssertId(await GetJsonAsync(client, $"/playlists/{playlist.Id}"), "ownerUserId", expected);
            AssertId((await GetJsonAsync(client, $"/playlists/{playlist.Id}/tracks")).GetProperty("items")[0], "ownerUserId", expected);
            AssertId((await GetJsonAsync(client, "/likes")).GetProperty("items")[0], "ownerUserId", expected);
            AssertId((await GetJsonAsync(client, $"/users/{expected}/listening-history"))[0], "ownerUserId", expected);
            AssertId(await GetJsonAsync(client, $"/users/{expected}/last-listened-track"), "ownerUserId", expected);
            AssertId((await GetJsonAsync(client, "/albums/recent"))[0], "ownerUserId", expected);

            using var start = await client.PostAsJsonAsync("/playback/queue/commands",
                new PlayBackCommandRequest(Guid.NewGuid(), 0, Guid.NewGuid(), new StartPlayBackOperationRequest(
                    new TrackPlayBackContextDto(track.Id), new BeginningPlayBackStartRequest())), Token);
            start.EnsureSuccessStatusCode();
            AssertId(FindTrack(await start.Content.ReadFromJsonAsync<JsonElement>(Token), track.Id), "artistUserId", expected);
            AssertId(FindTrack(await GetJsonAsync(client, "/playback/queue"), track.Id), "artistUserId", expected);
        }

        static JsonElement FindTrack(JsonElement snapshot, Guid trackId) =>
            snapshot.GetProperty("tracks").EnumerateArray().Single(track => track.GetProperty("id").GetGuid() == trackId);
    }
}
