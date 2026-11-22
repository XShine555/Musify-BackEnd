using Microsoft.EntityFrameworkCore;
using Musify.Application.Configuration;
using Musify.Application.Contracts;
using Musify.Application.Services;
using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Tests.Shared;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class GetTrackStreamQueryHandlerTests : HandlerTestBase
    {
        readonly IStreamTicketService _ticketService = Substitute.For<IStreamTicketService>();

        GetTrackStreamQueryHandler CreateHandler(PlayBackConfiguration? playback = null)
        {
            _ticketService.IssueTicket(Arg.Any<long?>(), Arg.Any<string>(), Arg.Any<long?>()).Returns(new StreamTicket("ticket-token", 60));

            var issuer = new TrackStreamIssuer(
                Database,
                _ticketService,
                TestConfigurations.Track(),
                TestConfigurations.StreamGateway("https://stream.musify.test"),
                playback ?? TestConfigurations.PlayBack(),
                TestClock.Create());

            return new GetTrackStreamQueryHandler(Database, issuer, playback ?? TestConfigurations.PlayBack(), NoOpLogger<GetTrackStreamQueryHandler>());
        }

        [Fact]
        public async Task Handle_ProcessedTrack_IssuesTicketAndRecordsListen()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(new GetTrackStreamQuery(track.Id, owner.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("ticket-token", result.AssertSuccess<TrackStreamResponse>().Ticket);
            Assert.Equal(60, result.AssertSuccess<TrackStreamResponse>().ExpiresInSeconds);
            Assert.Contains("audio-folder", result.AssertSuccess<TrackStreamResponse>().ManifestUrl);

            var history = Assert.Single(await Database.ListeningHistories.ToListAsync(TestContext.Current.CancellationToken));
            Assert.Equal(owner.Id, history.UserId);
            Assert.Equal(track.Id, history.TrackId);
            Assert.Equal(history.Id, result.AssertSuccess<TrackStreamResponse>().ListenId);
            Assert.False(history.IsCounted);
            Assert.Null(history.PlayedSeconds);
        }

        [Fact]
        public async Task Handle_TrackMissing_ReturnsNotFound()
        {
            var result = await CreateHandler().Handle(new GetTrackStreamQuery(Guid.NewGuid(), 1), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_AudioNotProcessedYet_ReturnsConflict()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner, audio: TestEntities.PendingAudio());
            await SeedAsync(owner, track);

            var result = await CreateHandler().Handle(new GetTrackStreamQuery(track.Id, owner.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Conflict>(result.Value);
        }

        [Fact]
        public async Task Handle_AnonymousUser_AnonymousListeningDisabled_ReturnsUnauthorized()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var handler = CreateHandler(TestConfigurations.PlayBack(allowAnonymousListening: false));

            var result = await handler.Handle(new GetTrackStreamQuery(track.Id, UserId: null), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<Unauthorized>(result.Value);
        }

        [Fact]
        public async Task Handle_AnonymousUser_AnonymousListeningEnabled_IssuesTicketWithoutRecordingHistory()
        {
            var owner = TestEntities.User();
            var track = TestEntities.Track(owner);
            await SeedAsync(owner, track);

            var handler = CreateHandler(TestConfigurations.PlayBack(allowAnonymousListening: true));

            var result = await handler.Handle(new GetTrackStreamQuery(track.Id, UserId: null), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("ticket-token", result.AssertSuccess<TrackStreamResponse>().Ticket);
            Assert.Empty(await Database.ListeningHistories.ToListAsync(TestContext.Current.CancellationToken));
        }
    }
}
