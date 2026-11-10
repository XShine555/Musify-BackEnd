using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Musify.Api.Tests.TestSupport;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Tracks.Responses;
using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;
using Musify.Infrastructure.Persistence;
using NSubstitute;
using Xunit;

namespace Musify.Api.Tests.Endpoints
{
    [Collection(ApiCollection.Name)]
    public sealed class AnonymousListeningEndpointsTests(ApiTestFixture fixture)
    {
        [Theory]
        [InlineData(true, 20)]
        [InlineData(true, 0)]
        [InlineData(false, 20)]
        public async Task AnonymousStreams_RespectPolicyAndDoNotCreatePersonalState(bool allowed, int seconds)
        {
            var token = TestContext.Current.CancellationToken;
            using var application = fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<PlayBackConfiguration>();
                services.AddSingleton(new PlayBackConfiguration
                {
                    MaximumItems = 1000,
                    AllowAnonymousListening = allowed,
                    AnonymousFragmentSeconds = seconds,
                    EstimatedAudioBytesPerSecond = 16000
                });
            }));
            using var scope = application.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<Database>();
            var owner = new User { Id = Random.Shared.NextInt64(1, long.MaxValue), Name = "Preview owner", NormalizedName = "PREVIEW OWNER" };
            var track = new Track
            {
                Title = "Anonymous preview",
                NormalizedTitle = "ANONYMOUS PREVIEW",
                OwnerUserId = owner.Id,
                Owner = owner,
                DurationSeconds = 120,
                Audio = new TrackAudio { FolderName = Guid.NewGuid().ToString(), TranscodeStatus = ProcessingStatus.Completed }
            };
            database.AddRange(owner, track);
            await database.SaveChangesAsync(token);
            fixture.StreamTicketService.IssueTicket(Arg.Is<long?>(value => value == null), Arg.Any<string>(), Arg.Any<long?>())
                .Returns(new StreamTicket("anonymous-ticket", 60));
            using var client = application.CreateClient();

            using var response = await client.GetAsync($"/tracks/{track.Id}/stream", token);
            Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, response.StatusCode);
            if (allowed)
            {
                var stream = await response.Content.ReadFromJsonAsync<TrackStreamResponse>(token);
                Assert.NotNull(stream);
                Assert.Null(stream.ListenId);
                Assert.Equal(seconds > 0 ? (int?)seconds : null, stream.PreviewDurationSeconds);
                long? expectedBytes = seconds > 0 ? (long)seconds * 16000 : null;
                fixture.StreamTicketService.Received().IssueTicket(Arg.Is<long?>(value => value == null),
                    Arg.Is<string>(prefix => prefix.Contains(track.Audio.FolderName)), Arg.Is<long?>(value => value == expectedBytes));
            }

            Assert.False(await database.ListeningHistories.AnyAsync(listen => listen.TrackId == track.Id, token));
            Assert.False(await database.PlayBackSessions.AnyAsync(session => session.UserId == owner.Id, token));
            Assert.False(await database.PlayBackQueueEntries.AnyAsync(entry => entry.TrackId == track.Id, token));
            using var queue = await client.GetAsync("/PlayBack/Queue", token);
            Assert.Equal(HttpStatusCode.Unauthorized, queue.StatusCode);
        }
    }
}

