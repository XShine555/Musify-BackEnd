using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Tracks;
using Musify.Application.Tracks.Responses;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Tracks
{
    public sealed class GetLastTrackListenedByUserIdQueryHandlerTests : HandlerTestBase
    {
        GetLastTrackListenedByUserIdQueryHandler CreateHandler() => new GetLastTrackListenedByUserIdQueryHandler(Database);

        [Fact]
        public async Task Handle_MultipleListens_ReturnsMostRecentlyListenedTrack()
        {
            var owner = TestEntities.User();
            var older = TestEntities.Track(owner, "Older listen");
            var newer = TestEntities.Track(owner, "Newer listen");
            await SeedAsync(
                owner, older, newer,
                TestEntities.ListeningHistory(owner.Id, older.Id, TestClock.Now.AddMinutes(-10)),
                TestEntities.ListeningHistory(owner.Id, newer.Id, TestClock.Now));

            var result = await CreateHandler().Handle(new GetLastTrackListenedByUserIdQuery(owner.Id, owner.Id), TestContext.Current.CancellationToken);

            result.AssertSuccess();
            Assert.Equal("Newer listen", result.AssertSuccess<TrackApplicationResponse>().Title);
        }

        [Fact]
        public async Task Handle_NoHistory_ReturnsNotFound()
        {
            var owner = TestEntities.User();
            await SeedAsync(owner);

            var result = await CreateHandler().Handle(new GetLastTrackListenedByUserIdQuery(owner.Id, owner.Id), TestContext.Current.CancellationToken);

            Assert.IsAssignableFrom<NotFound>(result.Value);
        }

        [Fact]
        public async Task Handle_AnotherUser_ReturnsForbidden()
        {
            var result = await CreateHandler().Handle(
                new GetLastTrackListenedByUserIdQuery(ViewerId: 2, UserId: 1),
                TestContext.Current.CancellationToken);

            result.AssertError<Forbidden>();
        }
    }
}
