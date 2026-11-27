using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.DataTransferObjects.CoAuthors;
using Musify.Api.DataTransferObjects.PlayLists;
using Musify.Api.DataTransferObjects.Users;
using Musify.Api.Tests.TestSupport;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class CoAuthorEndpointsTests(ApiTestFixture fixture)
    {
        CancellationToken Token => TestContext.Current.CancellationToken;

        static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);

        async Task<long> CreateUserAsync()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            using var response = await fixture.CreateAnonymousClient()
                .PostAsJsonAsync("/users", new CreateUserRequest(userId, $"user-{userId}", null, null), Token);
            response.EnsureSuccessStatusCode();
            return userId;
        }

        async Task<Guid> CreateTrackAsync(long ownerId)
        {
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var owner = await database.Users.SingleAsync(user => user.Id == ownerId, Token);
            var track = new Track
            {
                Title = "Shared Song",
                NormalizedTitle = "SHARED SONG",
                OwnerUserId = ownerId,
                Owner = owner,
                DurationSeconds = 120,
                Audio = new TrackAudio { FolderName = "folder", TranscodeStatus = ProcessingStatus.Completed }
            };
            database.Add(track);
            database.Add(new UserHasTrack { UserId = ownerId, TrackId = track.Id });
            await database.SaveChangesAsync(Token);
            return track.Id;
        }

        async Task<Guid> CreatePlayListAsync(long ownerId, PlaylistVisibility visibility)
        {
            using var client = fixture.CreateAuthenticatedClient(ownerId);
            using var response = await client.PostAsJsonAsync(
                "/playlists",
                new CreatePlayListRequest("Shared List", null, null, visibility),
                Token);
            response.EnsureSuccessStatusCode();
            var created = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
            return created.GetProperty("id").GetGuid();
        }

        async Task<HttpResponseMessage> InviteAsync(string resource, Guid id, long ownerId, long userId)
        {
            using var client = fixture.CreateAuthenticatedClient(ownerId);
            return await client.PostAsJsonAsync($"/{resource}/{id}/co-authors", new InviteCoAuthorRequest(userId), Token);
        }

        async Task<HttpResponseMessage> RespondAsync(string resource, Guid id, long userId, string decision)
        {
            using var client = fixture.CreateAuthenticatedClient(userId);
            return await client.PostAsync($"/{resource}/{id}/co-author-invitation/{decision}", null, Token);
        }

        async Task AcceptAsync(string resource, Guid id, long ownerId, long userId)
        {
            using var invited = await InviteAsync(resource, id, ownerId, userId);
            invited.EnsureSuccessStatusCode();
            using var accepted = await RespondAsync(resource, id, userId, "accept");
            accepted.EnsureSuccessStatusCode();
        }

        async Task<JsonElement> GetJsonAsync(long userId, string path)
        {
            using var client = fixture.CreateAuthenticatedClient(userId);
            using var response = await client.GetAsync(path, Token);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        }

        [Theory]
        [InlineData("tracks")]
        [InlineData("playlists")]
        public async Task CoAuthorRoutes_Anonymous_ReturnUnauthorized(string resource)
        {
            var id = Guid.NewGuid();
            using var client = fixture.CreateAnonymousClient();

            using var list = await client.GetAsync($"/{resource}/{id}/co-authors", Token);
            using var invite = await client.PostAsJsonAsync($"/{resource}/{id}/co-authors", new InviteCoAuthorRequest(1), Token);
            using var remove = await client.DeleteAsync($"/{resource}/{id}/co-authors/1", Token);
            using var accept = await client.PostAsync($"/{resource}/{id}/co-author-invitation/accept", null, Token);
            using var reject = await client.PostAsync($"/{resource}/{id}/co-author-invitation/reject", null, Token);

            Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, invite.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, remove.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, accept.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, reject.StatusCode);
        }

        [Fact]
        public async Task Track_InviteAcceptAndLeave_FollowsTheWholeFlowWithNotifications()
        {
            var ownerId = await CreateUserAsync();
            var inviteeId = await CreateUserAsync();
            var trackId = await CreateTrackAsync(ownerId);

            using var invited = await InviteAsync("tracks", trackId, ownerId, inviteeId);

            Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
            var member = await invited.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal(Text(inviteeId), member.GetProperty("userId").GetString());
            Assert.Equal("Pending", member.GetProperty("status").GetString());

            var unread = await GetJsonAsync(inviteeId, "/notifications/unread-count");
            Assert.Equal(1, unread.GetProperty("count").GetInt32());
            var notifications = await GetJsonAsync(inviteeId, "/notifications?unreadOnly=true");
            var notification = notifications.GetProperty("items")[0];
            Assert.Equal("CoAuthorInvitationReceived", notification.GetProperty("type").GetString());
            Assert.Equal("Track", notification.GetProperty("resourceKind").GetString());
            Assert.Equal(Text(ownerId), notification.GetProperty("actorUserId").GetString());
            Assert.Equal(trackId, notification.GetProperty("resourceId").GetGuid());

            var beforeAccept = await GetJsonAsync(ownerId, $"/tracks/{trackId}");
            Assert.Empty(beforeAccept.GetProperty("coAuthors").EnumerateArray());

            using var accepted = await RespondAsync("tracks", trackId, inviteeId, "accept");
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

            var asInvitee = await GetJsonAsync(inviteeId, $"/tracks/{trackId}");
            Assert.Equal("CoAuthor", asInvitee.GetProperty("role").GetString());
            var listed = Assert.Single(asInvitee.GetProperty("coAuthors").EnumerateArray());
            Assert.Equal(Text(inviteeId), listed.GetProperty("userId").GetString());
            Assert.Equal("Owner", (await GetJsonAsync(ownerId, $"/tracks/{trackId}")).GetProperty("role").GetString());
            var library = await GetJsonAsync(inviteeId, $"/tracks/users/{inviteeId}");
            Assert.Equal(trackId, library.GetProperty("items")[0].GetProperty("id").GetGuid());
            var ownerNotifications = await GetJsonAsync(ownerId, "/notifications");
            Assert.Equal(
                "CoAuthorInvitationAccepted",
                ownerNotifications.GetProperty("items")[0].GetProperty("type").GetString());

            using var leaveClient = fixture.CreateAuthenticatedClient(inviteeId);
            using var left = await leaveClient.DeleteAsync($"/tracks/{trackId}/co-authors/{inviteeId}", Token);
            Assert.Equal(HttpStatusCode.NoContent, left.StatusCode);
            var afterLeave = await GetJsonAsync(inviteeId, $"/tracks/users/{inviteeId}");
            Assert.Empty(afterLeave.GetProperty("items").EnumerateArray());
            var afterLeaveNotifications = await GetJsonAsync(ownerId, "/notifications");
            Assert.Equal(
                "CoAuthorLeft",
                afterLeaveNotifications.GetProperty("items")[0].GetProperty("type").GetString());
        }

        [Fact]
        public async Task Track_CoAuthorCanEditButCannotDeleteInviteOrRemoveTheOwner()
        {
            var ownerId = await CreateUserAsync();
            var coAuthorId = await CreateUserAsync();
            var otherId = await CreateUserAsync();
            var trackId = await CreateTrackAsync(ownerId);
            await AcceptAsync("tracks", trackId, ownerId, coAuthorId);
            using var client = fixture.CreateAuthenticatedClient(coAuthorId);

            using var edited = await client.PutAsJsonAsync(
                $"/tracks/{trackId}",
                new Musify.Api.DataTransferObjects.Tracks.ChangeTrackRequest("Edited", [Genre.Rock]),
                Token);
            using var deleted = await client.DeleteAsync($"/tracks/{trackId}", Token);
            using var invited = await client.PostAsJsonAsync(
                $"/tracks/{trackId}/co-authors",
                new InviteCoAuthorRequest(otherId),
                Token);
            using var removedOwner = await client.DeleteAsync($"/tracks/{trackId}/co-authors/{ownerId}", Token);

            Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, deleted.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, invited.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, removedOwner.StatusCode);
        }

        [Fact]
        public async Task Track_InviteErrors_MapToTheMatchingStatusCodes()
        {
            var ownerId = await CreateUserAsync();
            var inviteeId = await CreateUserAsync();
            var strangerId = await CreateUserAsync();
            var trackId = await CreateTrackAsync(ownerId);
            using var ownerClient = fixture.CreateAuthenticatedClient(ownerId);
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var missingUserId = long.MaxValue;
            while (await database.Users.AnyAsync(user => user.Id == missingUserId, Token))
                missingUserId--;

            using var invalid = await ownerClient.PostAsJsonAsync(
                $"/tracks/{trackId}/co-authors",
                new InviteCoAuthorRequest(0),
                Token);
            using var asStranger = await InviteAsync("tracks", trackId, strangerId, inviteeId);
            using var missingTrack = await InviteAsync("tracks", Guid.NewGuid(), ownerId, inviteeId);
            using var missingUser = await InviteAsync("tracks", trackId, ownerId, missingUserId);
            using var self = await InviteAsync("tracks", trackId, ownerId, ownerId);
            using var first = await InviteAsync("tracks", trackId, ownerId, inviteeId);
            using var duplicate = await InviteAsync("tracks", trackId, ownerId, inviteeId);

            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, asStranger.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, missingTrack.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, missingUser.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, self.StatusCode);
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        }

        [Fact]
        public async Task Track_RespondErrors_MapToTheMatchingStatusCodes()
        {
            var ownerId = await CreateUserAsync();
            var inviteeId = await CreateUserAsync();
            var trackId = await CreateTrackAsync(ownerId);
            using var invited = await InviteAsync("tracks", trackId, ownerId, inviteeId);
            invited.EnsureSuccessStatusCode();

            using var withoutInvitation = await RespondAsync("tracks", trackId, ownerId, "accept");
            using var accepted = await RespondAsync("tracks", trackId, inviteeId, "accept");
            using var acceptedAgain = await RespondAsync("tracks", trackId, inviteeId, "accept");
            using var rejectAfterAccept = await RespondAsync("tracks", trackId, inviteeId, "reject");

            Assert.Equal(HttpStatusCode.NotFound, withoutInvitation.StatusCode);
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, acceptedAgain.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, rejectAfterAccept.StatusCode);
        }

        [Fact]
        public async Task Track_RejectAndCancel_RemoveTheInvitation()
        {
            var ownerId = await CreateUserAsync();
            var rejectingId = await CreateUserAsync();
            var cancelledId = await CreateUserAsync();
            var trackId = await CreateTrackAsync(ownerId);
            (await InviteAsync("tracks", trackId, ownerId, rejectingId)).EnsureSuccessStatusCode();
            (await InviteAsync("tracks", trackId, ownerId, cancelledId)).EnsureSuccessStatusCode();

            using var rejected = await RespondAsync("tracks", trackId, rejectingId, "reject");
            using var ownerClient = fixture.CreateAuthenticatedClient(ownerId);
            using var cancelled = await ownerClient.DeleteAsync($"/tracks/{trackId}/co-authors/{cancelledId}", Token);
            var members = await GetJsonAsync(ownerId, $"/tracks/{trackId}/co-authors");

            Assert.Equal(HttpStatusCode.NoContent, rejected.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
            Assert.Empty(members.GetProperty("items").EnumerateArray());
            var cancelledNotifications = await GetJsonAsync(cancelledId, "/notifications");
            Assert.Empty(cancelledNotifications.GetProperty("items").EnumerateArray());
        }

        [Fact]
        public async Task Track_ListMembers_IsLimitedToTheOwnerAndAcceptedCoAuthors()
        {
            var ownerId = await CreateUserAsync();
            var strangerId = await CreateUserAsync();
            var trackId = await CreateTrackAsync(ownerId);
            using var strangerClient = fixture.CreateAuthenticatedClient(strangerId);

            using var asStranger = await strangerClient.GetAsync($"/tracks/{trackId}/co-authors", Token);
            using var missing = await strangerClient.GetAsync($"/tracks/{Guid.NewGuid()}/co-authors", Token);

            Assert.Equal(HttpStatusCode.Forbidden, asStranger.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }

        [Fact]
        public async Task PlayList_CoAuthorEditsButCannotChangeVisibilityDeleteOrInvite()
        {
            var ownerId = await CreateUserAsync();
            var coAuthorId = await CreateUserAsync();
            var otherId = await CreateUserAsync();
            var playListId = await CreatePlayListAsync(ownerId, PlaylistVisibility.Private);
            await AcceptAsync("playlists", playListId, ownerId, coAuthorId);
            using var client = fixture.CreateAuthenticatedClient(coAuthorId);

            using var renamed = await client.PutAsJsonAsync(
                $"/playlists/{playListId}",
                new ChangePlayListRequest("Renamed", null, PlaylistVisibility.Private),
                Token);
            using var madePublic = await client.PutAsJsonAsync(
                $"/playlists/{playListId}",
                new ChangePlayListRequest("Renamed", null, PlaylistVisibility.Public),
                Token);
            using var deleted = await client.DeleteAsync($"/playlists/{playListId}", Token);
            using var invited = await client.PostAsJsonAsync(
                $"/playlists/{playListId}/co-authors",
                new InviteCoAuthorRequest(otherId),
                Token);

            Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
            var body = await renamed.Content.ReadFromJsonAsync<JsonElement>(Token);
            Assert.Equal("CoAuthor", body.GetProperty("role").GetString());
            Assert.Equal(Text(coAuthorId), body.GetProperty("coAuthors")[0].GetProperty("userId").GetString());
            Assert.Equal(HttpStatusCode.Forbidden, madePublic.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, deleted.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, invited.StatusCode);
        }

        [Fact]
        public async Task PlayList_PrivateOnlyForOwnerAndAcceptedCoAuthors()
        {
            var ownerId = await CreateUserAsync();
            var coAuthorId = await CreateUserAsync();
            var pendingId = await CreateUserAsync();
            var strangerId = await CreateUserAsync();
            var playListId = await CreatePlayListAsync(ownerId, PlaylistVisibility.Private);
            await AcceptAsync("playlists", playListId, ownerId, coAuthorId);
            (await InviteAsync("playlists", playListId, ownerId, pendingId)).EnsureSuccessStatusCode();

            using var asCoAuthor = await fixture.CreateAuthenticatedClient(coAuthorId).GetAsync($"/playlists/{playListId}", Token);
            using var tracksAsCoAuthor = await fixture.CreateAuthenticatedClient(coAuthorId).GetAsync($"/playlists/{playListId}/tracks", Token);
            using var asPending = await fixture.CreateAuthenticatedClient(pendingId).GetAsync($"/playlists/{playListId}", Token);
            using var asStranger = await fixture.CreateAuthenticatedClient(strangerId).GetAsync($"/playlists/{playListId}", Token);
            var listed = await GetJsonAsync(coAuthorId, $"/playlists/users/{coAuthorId}");

            Assert.Equal(HttpStatusCode.OK, asCoAuthor.StatusCode);
            Assert.Equal(HttpStatusCode.OK, tracksAsCoAuthor.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, asPending.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, asStranger.StatusCode);
            Assert.Equal(playListId, listed.GetProperty("items")[0].GetProperty("id").GetGuid());
        }

        [Fact]
        public async Task PlayList_InviteErrors_MapToTheMatchingStatusCodes()
        {
            var ownerId = await CreateUserAsync();
            var inviteeId = await CreateUserAsync();
            var strangerId = await CreateUserAsync();
            var playListId = await CreatePlayListAsync(ownerId, PlaylistVisibility.Public);

            using var asStranger = await InviteAsync("playlists", playListId, strangerId, inviteeId);
            using var missing = await InviteAsync("playlists", Guid.NewGuid(), ownerId, inviteeId);
            using var first = await InviteAsync("playlists", playListId, ownerId, inviteeId);
            using var duplicate = await InviteAsync("playlists", playListId, ownerId, inviteeId);
            using var pendingAccess = await fixture.CreateAuthenticatedClient(inviteeId)
                .PutAsJsonAsync(
                    $"/playlists/{playListId}",
                    new ChangePlayListRequest("Hijacked", null, PlaylistVisibility.Public),
                    Token);

            Assert.Equal(HttpStatusCode.Forbidden, asStranger.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, pendingAccess.StatusCode);
        }
    }
}
