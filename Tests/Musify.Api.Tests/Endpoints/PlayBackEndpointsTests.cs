using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Api.DataTransferObjects.PlayBack.Contexts;
using Musify.Api.DataTransferObjects.PlayBack.Operations;
using Musify.Api.DataTransferObjects.PlayBack.Settings;
using Musify.Api.DataTransferObjects.PlayBack.Starts;
using Musify.Api.DataTransferObjects.Users;
using Musify.Api.Tests.TestSupport;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.ValueObjects;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class PlayBackEndpointsTests(ApiTestFixture fixture)
    {
        CancellationToken Token => TestContext.Current.CancellationToken;

        sealed record SeededPlayBack(long UserId, Guid TrackId);

        async Task<SeededPlayBack> SeedAsync()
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
            return new SeededPlayBack(userId, track.Id);
        }

        [Fact]
        public async Task Anonymous_QueueAndCommands_RequireAuthentication()
        {
            using var client = fixture.CreateAnonymousClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/playback/queue", Token)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/playback/hub", Token)).StatusCode);
            var command = new PlayBackCommandRequest(Guid.NewGuid(), 0, Guid.NewGuid(), new TakeOverPlayBackOperationRequest());
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/playback/queue/commands", command, Token)).StatusCode);
        }

        async Task SeedDeviceAsync(long userId, Guid deviceId, string name, int secondsSinceLastSeen = 0)
        {
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var lastSeenAt = DateTime.UtcNow.AddSeconds(-secondsSinceLastSeen);
            database.PlayBackDevices.Add(new Musify.Domain.Entities.PlayBack.PlayBackDevice
            {
                UserId = userId,
                DeviceId = deviceId,
                Name = name,
                Type = PlayBackDeviceType.Web,
                ConnectedAt = lastSeenAt,
                LastSeenAt = lastSeenAt
            });
            await database.SaveChangesAsync(Token);
        }

        [Fact]
        public async Task Devices_RequireAuthentication_AndListOnlyOnlineDevicesOfTheUser()
        {
            var (userId, _) = await SeedAsync();
            var (otherUserId, _) = await SeedAsync();
            var onlineId = Guid.NewGuid();
            await SeedDeviceAsync(userId, onlineId, "Chrome - Windows");
            await SeedDeviceAsync(userId, Guid.NewGuid(), "Stale", secondsSinceLastSeen: 3600);
            await SeedDeviceAsync(otherUserId, Guid.NewGuid(), "Someone else");
            using var anonymous = fixture.CreateAnonymousClient();
            using var client = fixture.CreateAuthenticatedClient(userId);

            var unauthorized = await anonymous.GetAsync("/playback/devices", Token);
            var devices = await client.GetFromJsonAsync<List<PlayBackDeviceResponse>>("/playback/devices", Token);

            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
            var device = Assert.Single(devices!);
            Assert.Equal(onlineId, device.Id);
            Assert.Equal(PlayBackDeviceType.Web, device.Type);
            Assert.False(device.IsActive);
        }

        [Fact]
        public async Task Transfer_MovesOwnershipToAnOnlineDevice_AndRejectsAnOfflineOne()
        {
            var (userId, trackId) = await SeedAsync();
            var ownerDeviceId = Guid.NewGuid();
            var targetDeviceId = Guid.NewGuid();
            var offlineDeviceId = Guid.NewGuid();
            await SeedDeviceAsync(userId, ownerDeviceId, "Owner");
            await SeedDeviceAsync(userId, targetDeviceId, "Target");
            await SeedDeviceAsync(userId, offlineDeviceId, "Offline", secondsSinceLastSeen: 3600);
            using var client = fixture.CreateAuthenticatedClient(userId);
            var started = await client.PostAsJsonAsync("/playback/queue/commands", new PlayBackCommandRequest(Guid.NewGuid(), 0, ownerDeviceId,
                new StartPlayBackOperationRequest(new TrackPlayBackContextDto(trackId), new BeginningPlayBackStartRequest())), Token);
            started.EnsureSuccessStatusCode();
            var snapshot = (await started.Content.ReadFromJsonAsync<PlayBackSnapshotResponse>(Token))!;

            var rejected = await client.PostAsJsonAsync("/playback/queue/commands", new PlayBackCommandRequest(Guid.NewGuid(), snapshot.Version, ownerDeviceId,
                new TransferPlayBackOperationRequest(offlineDeviceId)), Token);
            var transferred = await client.PostAsJsonAsync("/playback/queue/commands", new PlayBackCommandRequest(Guid.NewGuid(), snapshot.Version, ownerDeviceId,
                new TransferPlayBackOperationRequest(targetDeviceId)), Token);

            Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
            transferred.EnsureSuccessStatusCode();
            var moved = (await transferred.Content.ReadFromJsonAsync<PlayBackSnapshotResponse>(Token))!;
            Assert.Equal(targetDeviceId, moved.State.ActiveDeviceId);
            Assert.True(moved.State.IsPlaying);
            var devices = (await client.GetFromJsonAsync<List<PlayBackDeviceResponse>>("/playback/devices", Token))!;
            Assert.Equal(targetDeviceId, Assert.Single(devices, device => device.IsActive).Id);
        }

        [Fact]
        public async Task Start_Retry_Conflict_AndUserIsolation_UsePersistentState()
        {
            var (userId, trackId) = await SeedAsync();
            using var client = fixture.CreateAuthenticatedClient(userId);
            var command = new PlayBackCommandRequest(Guid.NewGuid(), 0, Guid.NewGuid(),
                new StartPlayBackOperationRequest(new TrackPlayBackContextDto(trackId), new BeginningPlayBackStartRequest()));
            var response = await client.PostAsJsonAsync("/playback/queue/commands", command, Token);
            response.EnsureSuccessStatusCode();
            var started = (await response.Content.ReadFromJsonAsync<PlayBackSnapshotResponse>(Token))!;
            Assert.Single(started.State.Items, item => item.Section == PlayBackQueueSection.Context);
            var retry = await client.PostAsJsonAsync("/playback/queue/commands", command, Token);
            retry.EnsureSuccessStatusCode();
            Assert.Equal(started.Version, (await retry.Content.ReadFromJsonAsync<PlayBackSnapshotResponse>(Token))!.Version);
            var stale = await client.PostAsJsonAsync("/playback/queue/commands", command with { CommandId = Guid.NewGuid() }, Token);
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

            var (otherUser, _) = await SeedAsync();
            using var other = fixture.CreateAuthenticatedClient(otherUser);
            Assert.Empty((await other.GetFromJsonAsync<PlayBackSnapshotResponse>("/playback/queue", Token))!.State.Items);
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
            var startedResponse = await owner.PostAsJsonAsync("/playback/queue/commands", start, Token);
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
                var response = await remote.PostAsJsonAsync("/playback/queue/commands",
                    new PlayBackCommandRequest(Guid.NewGuid(), snapshot.Version, remoteDeviceId, operation), Token);
                response.EnsureSuccessStatusCode();
                snapshot = await response.Content.ReadFromJsonAsync<PlayBackSnapshotResponse>(Token);
                Assert.NotNull(snapshot);
                Assert.Equal(ownerDeviceId, snapshot.State.ActiveDeviceId);

                var observed = await owner.GetFromJsonAsync<PlayBackSnapshotResponse>("/playback/queue", Token);
                Assert.NotNull(observed);
                Assert.Equal(snapshot.Version, observed.Version);
                Assert.Equal(snapshot.State.IsPlaying, observed.State.IsPlaying);
                Assert.Equal(snapshot.State.PositionRevision, observed.State.PositionRevision);
            }

            Assert.True(snapshot.State.IsPlaying);
            Assert.Equal(PlayBackRepeatMode.Track, snapshot.State.Repeat);
            Assert.Equal(30, snapshot.State.PositionSeconds);
            Assert.True(snapshot.State.PositionRevision > 0);

            var forbidden = await remote.PostAsJsonAsync("/playback/queue/commands",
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
                client.PostAsJsonAsync("/playback/queue/commands", command, Token),
                client.PostAsJsonAsync("/playback/queue/commands", command, Token));
            foreach (var response in responses)
            {
                response.EnsureSuccessStatusCode();
            }

            var snapshot = await client.GetFromJsonAsync<PlayBackSnapshotResponse>("/playback/queue", Token);
            Assert.NotNull(snapshot);
            Assert.Equal(1, snapshot.Version);
            Assert.Single(snapshot.State.Items, item => item.Section == PlayBackQueueSection.Context);
            Assert.Equal(snapshot.State.Items.Count, snapshot.State.Items.DistinctBy(item => item.TrackId).Count());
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
            var responses = await Task.WhenAll(commands.Select(command => client.PostAsJsonAsync("/playback/queue/commands", command, Token)));
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
            Assert.Equal(1, (await client.GetFromJsonAsync<PlayBackSnapshotResponse>("/playback/queue", Token))!.Version);
        }

        [Fact]
        public async Task ConcurrentNext_AdvancesOnce_AndAppendsOneAutoplayBatch()
        {
            var (userId, trackId) = await SeedAsync();
            await SeedCatalogAsync(userId, trackCount: 60);
            using var client = fixture.CreateAuthenticatedClient(userId);
            var snapshot = await SendAsync(client, 0, new StartPlayBackOperationRequest(
                new TrackPlayBackContextDto(trackId), new BeginningPlayBackStartRequest()));

            while (CountUpcoming(snapshot) >= 10)
            {
                snapshot = await SendAsync(client, snapshot.Version, NextFrom(snapshot));
            }

            var operation = NextFrom(snapshot);
            var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => client.PostAsJsonAsync(
                "/playback/queue/commands",
                new PlayBackCommandRequest(Guid.NewGuid(), snapshot.Version, _deviceId, operation),
                Token)));

            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);

            var committed = await client.GetFromJsonAsync<PlayBackSnapshotResponse>("/playback/queue", Token);
            Assert.NotNull(committed);
            Assert.Equal(snapshot.Version + 1, committed.Version);
            Assert.Equal(CountUpcoming(snapshot) + 19, CountUpcoming(committed));
            Assert.Equal(committed.State.Items.Count, committed.State.Items.DistinctBy(item => item.TrackId).Count());
        }

        static readonly Guid _deviceId = Guid.NewGuid();

        static NextPlayBackOperationRequest NextFrom(PlayBackSnapshotResponse snapshot) =>
            new NextPlayBackOperationRequest(snapshot.State.CurrentEntryId.GetValueOrDefault());

        static int CountUpcoming(PlayBackSnapshotResponse snapshot) =>
            snapshot.State.Items.Count - 1
                - snapshot.State.Items.TakeWhile(item => item.Id != snapshot.State.CurrentEntryId).Count();

        async Task<PlayBackSnapshotResponse> SendAsync(HttpClient client, long version, PlayBackOperationRequest operation)
        {
            var response = await client.PostAsJsonAsync(
                "/playback/queue/commands",
                new PlayBackCommandRequest(Guid.NewGuid(), version, _deviceId, operation),
                Token);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<PlayBackSnapshotResponse>(Token)
                ?? throw new InvalidOperationException("The command returned no snapshot.");
        }

        async Task SeedCatalogAsync(long userId, int trackCount)
        {
            using var scope = fixture.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var owner = await database.Users.SingleAsync(user => user.Id == userId, Token);

            database.Tracks.AddRange(Enumerable.Range(0, trackCount).Select(index => new Track
            {
                Title = $"Catalog track {index}",
                NormalizedTitle = $"CATALOG TRACK {index}",
                OwnerUserId = userId,
                Owner = owner,
                DurationSeconds = 120,
                Audio = new TrackAudio { FolderName = $"catalog-{index}", TranscodeStatus = ProcessingStatus.Completed }
            }));
            await database.SaveChangesAsync(Token);
        }
    }
}
