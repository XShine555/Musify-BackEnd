using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.DataTransferObjects.Administration;
using Musify.Api.DataTransferObjects.Users;
using Musify.Api.Tests.TestSupport;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class AdminCoAuthorEndpointsTests(ApiTestFixture fixture)
    {
        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task<long> CreateUserAsync()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            using var response = await fixture.CreateAnonymousClient()
                .PostAsJsonAsync("/users", new CreateUserRequest(userId, $"user-{userId}", null, null), Token);
            response.EnsureSuccessStatusCode();
            return userId;
        }

        async Task<Guid> SeedTrackWithCoAuthorAsync(long ownerId, long coAuthorId)
        {
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var owner = await database.Users.SingleAsync(user => user.Id == ownerId, Token);
            var track = new Track
            {
                Title = "Admin Song",
                NormalizedTitle = "ADMIN SONG",
                OwnerUserId = ownerId,
                Owner = owner,
                DurationSeconds = 100,
                Audio = new TrackAudio { FolderName = "folder", TranscodeStatus = ProcessingStatus.Completed }
            };
            database.Add(track);
            database.Add(new TrackCoAuthor
            {
                TrackId = track.Id,
                UserId = coAuthorId,
                InvitedByUserId = ownerId,
                Status = CoAuthorStatus.Accepted,
                InvitedAt = DateTime.UtcNow,
                AcceptedAt = DateTime.UtcNow
            });
            database.Add(new UserHasTrack { UserId = coAuthorId, TrackId = track.Id });
            await database.SaveChangesAsync(Token);
            return track.Id;
        }

        async Task<Guid> SeedPlayListWithCoAuthorAsync(long ownerId, long coAuthorId, CoAuthorStatus status)
        {
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var owner = await database.Users.SingleAsync(user => user.Id == ownerId, Token);
            var playList = new PlayList
            {
                Name = "Admin List",
                NormalizedName = "ADMIN LIST",
                UserId = ownerId,
                User = owner,
                Visibility = PlaylistVisibility.Public
            };
            database.Add(playList);
            database.Add(new PlayListCoAuthor
            {
                PlayListId = playList.Id,
                UserId = coAuthorId,
                InvitedByUserId = ownerId,
                Status = status,
                InvitedAt = DateTime.UtcNow,
                AcceptedAt = status == CoAuthorStatus.Accepted ? DateTime.UtcNow : null
            });
            await database.SaveChangesAsync(Token);
            return playList.Id;
        }

        [Theory]
        [InlineData("tracks")]
        [InlineData("playlists")]
        public async Task Remove_AnonymousAndNonAdministrator_AreRejected(string resource)
        {
            var userId = await CreateUserAsync();
            var path = $"/admin/{resource}/{Guid.NewGuid()}/co-authors/{userId}/removal";
            var body = new AdminDeletionRequest("Reason");

            using var anonymous = await fixture.CreateAnonymousClient().PostAsJsonAsync(path, body, Token);
            using var regular = await fixture.CreateAuthenticatedClient(userId).PostAsJsonAsync(path, body, Token);

            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, regular.StatusCode);
        }

        [Fact]
        public async Task RemoveTrackCoAuthor_Administrator_RemovesTheCoAuthorAndLogsTheChange()
        {
            var ownerId = await CreateUserAsync();
            var coAuthorId = await CreateUserAsync();
            var adminId = await CreateUserAsync();
            var trackId = await SeedTrackWithCoAuthorAsync(ownerId, coAuthorId);
            using var admin = fixture.CreateAdministratorClient(adminId);

            var listed = await admin.GetFromJsonAsync<JsonElement>($"/admin/tracks?search=ADMIN SONG&ownerUserId={ownerId}", Token);
            Assert.Equal(
                coAuthorId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                listed.GetProperty("items")[0].GetProperty("coAuthors")[0].GetProperty("userId").GetString());

            using var removed = await admin.PostAsJsonAsync(
                $"/admin/tracks/{trackId}/co-authors/{coAuthorId}/removal",
                new AdminDeletionRequest("Abuse report"),
                Token);
            using var again = await admin.PostAsJsonAsync(
                $"/admin/tracks/{trackId}/co-authors/{coAuthorId}/removal",
                new AdminDeletionRequest("Abuse report"),
                Token);
            using var withoutReason = await admin.PostAsJsonAsync(
                $"/admin/tracks/{trackId}/co-authors/{coAuthorId}/removal",
                new AdminDeletionRequest(""),
                Token);

            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, withoutReason.StatusCode);
            var activity = await admin.GetFromJsonAsync<JsonElement>("/admin/activity?pageSize=100", Token);
            Assert.Contains(
                activity.GetProperty("items").EnumerateArray(),
                item => item.GetProperty("resourceId").GetGuid() == trackId
                    && item.GetProperty("change").GetString() == "CoAuthorRemoved");
            var notifications = await fixture.CreateAuthenticatedClient(coAuthorId)
                .GetFromJsonAsync<JsonElement>("/notifications", Token);
            Assert.Equal("CoAuthorRemoved", notifications.GetProperty("items")[0].GetProperty("type").GetString());
        }

        [Fact]
        public async Task RemovePlayListCoAuthor_AdministratorCancelsAPendingInvitation()
        {
            var ownerId = await CreateUserAsync();
            var inviteeId = await CreateUserAsync();
            var adminId = await CreateUserAsync();
            var playListId = await SeedPlayListWithCoAuthorAsync(ownerId, inviteeId, CoAuthorStatus.Pending);
            using var admin = fixture.CreateAdministratorClient(adminId);

            using var removed = await admin.PostAsJsonAsync(
                $"/admin/playlists/{playListId}/co-authors/{inviteeId}/removal",
                new AdminDeletionRequest("Spam"),
                Token);

            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            Assert.False(await database.PlayListCoAuthors.AnyAsync(item => item.PlayListId == playListId, Token));
        }
    }
}
