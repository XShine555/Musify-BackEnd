using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Musify.Api.DataTransferObjects.Users;
using Musify.Api.Tests.TestSupport;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Contexts;
using Musify.Application.PlayBack.Models.Starts;
using Musify.Application.PlayBack.Responses;
using Musify.Domain.Entities;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name) ]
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
                Title = "Queue track", NormalizedTitle = "QUEUE TRACK", OwnerUserId = userId,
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
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/PlayBack/Events", Token)).StatusCode);
            var command = new PlayBackCommand(Guid.NewGuid(), 0, Guid.NewGuid(), new TakeOverPlayBackOperation());
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/PlayBack/Queue/Commands", command, Token)).StatusCode);
        }

        [Fact]
        public async Task Start_Retry_Conflict_AndUserIsolation_UsePersistentState()
        {
            var (userId, trackId) = await SeedAsync();
            using var client = fixture.CreateAuthenticatedClient(userId);
            var command = new PlayBackCommand(Guid.NewGuid(), 0, Guid.NewGuid(),
                new StartPlayBackOperation(new TrackPlayBackContext(trackId), new BeginningPlayBackStart()));
            var response = await client.PostAsJsonAsync("/PlayBack/Queue/Commands", command, Token);
            response.EnsureSuccessStatusCode();
            var started = (await response.Content.ReadFromJsonAsync<PlayBackSnapshot>(Token))!;
            Assert.Single(started.State.Items);
            var retry = await client.PostAsJsonAsync("/PlayBack/Queue/Commands", command, Token);
            retry.EnsureSuccessStatusCode();
            Assert.Equal(started.Version, (await retry.Content.ReadFromJsonAsync<PlayBackSnapshot>(Token))!.Version);
            var stale = await client.PostAsJsonAsync("/PlayBack/Queue/Commands", command with { CommandId = Guid.NewGuid() }, Token);
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

            var (otherUser, _) = await SeedAsync();
            using var other = fixture.CreateAuthenticatedClient(otherUser);
            Assert.Empty((await other.GetFromJsonAsync<PlayBackSnapshot>("/PlayBack/Queue", Token))!.State.Items);
        }

        [Fact]
        public async Task ConcurrentFirstCommands_CommitOnlyOneVersion()
        {
            var (userId, trackId) = await SeedAsync();
            using var client = fixture.CreateAuthenticatedClient(userId);
            var commands = Enumerable.Range(0, 2).Select(_ => new PlayBackCommand(Guid.NewGuid(), 0, Guid.NewGuid(),
                new StartPlayBackOperation(new TrackPlayBackContext(trackId), new BeginningPlayBackStart())));
            var responses = await Task.WhenAll(commands.Select(command => client.PostAsJsonAsync("/PlayBack/Queue/Commands", command, Token)));
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
            Assert.Equal(1, (await client.GetFromJsonAsync<PlayBackSnapshot>("/PlayBack/Queue", Token))!.Version);
        }
    }
}
