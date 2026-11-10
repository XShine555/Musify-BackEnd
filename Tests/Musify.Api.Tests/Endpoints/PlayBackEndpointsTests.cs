using System.Net;
using Musify.Api.DataTransferObjects.PlayBack.Settings;
using Musify.Domain.ValueObjects.PlayBack;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Musify.Api.DataTransferObjects.Users;
using Musify.Api.Tests.TestSupport;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Api.DataTransferObjects.PlayBack.Operations;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Starts;

using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class PlayBackEndpointsTests(ApiTestFixture fixture)
    {
        CancellationToken Token => TestContext.Current.CancellationToken;

        async Task<(long UserId, Guid TrackId)> SeedAsync()
        {
            var userId = Random.Shared.NextInt64(1, long.MaxValue);
            var created = await fixture.CreateAnonymousClient().PostAsJsonAsync("/users", new CreateUserRequest(userId, $"queue-{userId}", null, null), Token);
            created.EnsureSuccessStatusCode();
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var track = new Track
            {
                Title = "Queue track",
                NormalizedTitle = "QUEUE TRACK",
                OwnerUserId = userId,
                Owner = await database.Users.SingleAsync(u => u.Id == userId, Token),
                DurationSeconds = 120,
                Audio = new TrackAudio { FolderName = "queue-audio", TranscodeStatus = ProcessingStatus.Completed }
            };
            database.Tracks.Add(track);
            await database.SaveChangesAsync(Token);
            return (userId, track.Id);
        }

        [Fact]
        public async Task Anonymous_QueueAndCommands_RequireAuthentication()
        {
            using var client = fixture.CreateAnonymousClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/PlayBack/Queue", Token)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/PlayBack/Hub", Token)).StatusCode);
            var command = new PlayBackCommandRequest(Guid.NewGuid(), 0, Guid.NewGuid(), new TakeOverPlayBackOperationRequest());
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/PlayBack/Queue/Commands", command, Token)).StatusCode);
        }

        [Fact]
        public async Task Start_Retry_Conflict_AndUserIsolation_UsePersistentState()
        {
            var (userId, trackId) = await SeedAsync();
            using var client = fixture.CreateAuthenticatedClient(userId);
            var command = new PlayBackCommandRequest(Guid.NewGuid(), 0, Guid.NewGuid(),
                new StartPlayBackOperationRequest(new TrackPlayBackContextDto(trackId), new BeginningPlayBackStartRequest()));
            var response = await client.PostAsJsonAsync("/PlayBack/Queue/Commands", command, Token);
            response.EnsureSuccessStatusCode();
            var started = (await response.Content.ReadFromJsonAsync<PlayBackSnapshotResponse>(Token))!;
            Assert.Single(started.State.Items);
            var retry = await client.PostAsJsonAsync("/PlayBack/Queue/Commands", command, Token);
            retry.EnsureSuccessStatusCode();
            Assert.Equal(started.Version, (await retry.Content.ReadFromJsonAsync<PlayBackSnapshotResponse>(Token))!.Version);
            var stale = await client.PostAsJsonAsync("/PlayBack/Queue/Commands", command with { CommandId = Guid.NewGuid() }, Token);
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

            var (otherUser, _) = await SeedAsync();
            using var other = fixture.CreateAuthenticatedClient(otherUser);
            Assert.Empty((await other.GetFromJsonAsync<PlayBackSnapshotResponse>("/PlayBack/Queue", Token))!.State.Items);
        }

        [Fact]
        public async Task RemoteDevice_CanPauseResumeSeekAndRepeat_WithoutChangingTheAudioDevice()
        {
            var (userId, trackId) = await SeedAsync();
            using var owner = fixture.CreateAuthenticatedClient(userId);
            using var remote = fixture.CreateAuthenticatedClient(userId);
            var ownerDeviceId = Guid.NewGuid();
            var remoteDeviceId = Guid.NewGuid();
            var start = new PlayBackCommandRequest(Guid.NewGuid(), 0, ownerDeviceId,
                new StartPlayBackOperationRequest(new TrackPlayBackContextDto(trackId), new BeginningPlayBackStartRequest()));
            var startedResponse = await owner.PostAsJsonAsync("/PlayBack/Queue/Commands", start, Token);
            startedResponse.EnsureSuccessStatusCode();
            var snapshot = await startedResponse.Content.ReadFromJsonAsync<PlayBackSnapshotResponse>(Token);
            Assert.NotNull(snapshot);
            Assert.NotNull(snapshot.State.CurrentEntryId);
            var entryId = snapshot.State.CurrentEntryId.Value;
            var operations = new PlayBackOperationRequest[]
            {
                new SetPlayingPlayBackOperationRequest(entryId, IsPlaying: false),
                new SeekPlayBackOperationRequest(entryId, 30),
                new SettingsPlayBackOperationRequest([new RepeatPlayBackSettingRequest(PlayBackRepeatMode.Track)]),
                new SetPlayingPlayBackOperationRequest(entryId, IsPlaying: true)
            };

            foreach (var operation in operations)
            {
                var response = await remote.PostAsJsonAsync("/PlayBack/Queue/Commands",
                    new PlayBackCommandRequest(Guid.NewGuid(), snapshot.Version, remoteDeviceId, operation), Token);
                response.EnsureSuccessStatusCode();
                snapshot = await response.Content.ReadFromJsonAsync<PlayBackSnapshotResponse>(Token);
                Assert.NotNull(snapshot);
                Assert.Equal(ownerDeviceId, snapshot.State.ActiveDeviceId);

                var observed = await owner.GetFromJsonAsync<PlayBackSnapshotResponse>("/PlayBack/Queue", Token);
                Assert.NotNull(observed);
                Assert.Equal(snapshot.Version, observed.Version);
                Assert.Equal(snapshot.State.IsPlaying, observed.State.IsPlaying);
                Assert.Equal(snapshot.State.PositionRevision, observed.State.PositionRevision);
            }

            Assert.True(snapshot.State.IsPlaying);
            Assert.Equal(PlayBackRepeatMode.Track, snapshot.State.Repeat);
            Assert.Equal(30, snapshot.State.PositionSeconds);
            Assert.True(snapshot.State.PositionRevision > 0);

            var forbidden = await remote.PostAsJsonAsync("/PlayBack/Queue/Commands",
                new PlayBackCommandRequest(Guid.NewGuid(), snapshot.Version, remoteDeviceId,
                    new EndedPlayBackOperationRequest(entryId)), Token);
            Assert.Equal(HttpStatusCode.Conflict, forbidden.StatusCode);
        }

        [Fact]
        public async Task ConcurrentIdenticalRetries_CommitOneQueueAndOneReceipt()
        {
            var (userId, trackId) = await SeedAsync();
            using var client = fixture.CreateAuthenticatedClient(userId);
            var command = new PlayBackCommandRequest(Guid.NewGuid(), 0, Guid.NewGuid(),
                new StartPlayBackOperationRequest(new TrackPlayBackContextDto(trackId), new BeginningPlayBackStartRequest()));
            var responses = await Task.WhenAll(
                client.PostAsJsonAsync("/PlayBack/Queue/Commands", command, Token),
                client.PostAsJsonAsync("/PlayBack/Queue/Commands", command, Token));
            foreach (var response in responses)
            {
                response.EnsureSuccessStatusCode();
            }

            var snapshot = await client.GetFromJsonAsync<PlayBackSnapshotResponse>("/PlayBack/Queue", Token);
            Assert.NotNull(snapshot);
            Assert.Equal(1, snapshot.Version);
            Assert.Single(snapshot.State.Items);
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var receiptId = $"{userId}:{command.CommandId}";
            var receipts = await database.PlayBackCommandReceipts.Where(receipt => receipt.Id == receiptId).ToListAsync(Token);
            Assert.StartsWith("v1:", Assert.Single(receipts).FingerPrint);
        }

        [Fact]
        public async Task ConcurrentFirstCommands_CommitOnlyOneVersion()
        {
            var (userId, trackId) = await SeedAsync();
            using var client = fixture.CreateAuthenticatedClient(userId);
            var commands = Enumerable.Range(0, 2).Select(_ => new PlayBackCommandRequest(Guid.NewGuid(), 0, Guid.NewGuid(),
                new StartPlayBackOperationRequest(new TrackPlayBackContextDto(trackId), new BeginningPlayBackStartRequest())));
            var responses = await Task.WhenAll(commands.Select(command => client.PostAsJsonAsync("/PlayBack/Queue/Commands", command, Token)));
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
            Assert.Equal(1, (await client.GetFromJsonAsync<PlayBackSnapshotResponse>("/PlayBack/Queue", Token))!.Version);
        }
    }
}
