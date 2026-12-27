using Musify.Application.Shared.Results;
using Musify.Application.Tests.TestSupport;
using Musify.Application.Users;
using Musify.Application.Users.Responses;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.Users
{
    public sealed class GetListeningStatsQueryHandlerTests : HandlerTestBase
    {
        GetListeningStatsQueryHandler CreateHandler() => new GetListeningStatsQueryHandler(Database, TestClock.Create());

        async Task<ListeningStatsResponse> GetStatsAsync(long userId)
        {
            var result = await CreateHandler().Handle(
                new GetListeningStatsQuery(userId, userId),
                TestContext.Current.CancellationToken);

            return result.AssertSuccess<ListeningStatsResponse>();
        }

        [Fact]
        public async Task Handle_NoHistory_ReturnsZeroes()
        {
            var user = TestEntities.User();
            await SeedAsync(user);

            var result = await GetStatsAsync(user.Id);

            Assert.Equal(0, result.TracksThisWeek);
            Assert.Equal(0, result.SecondsThisWeek);
            Assert.Equal(0, result.StreakDays);
        }

        [Fact]
        public async Task Handle_ListensThisWeek_CountsDistinctTracksAndTotalSeconds()
        {
            var user = TestEntities.User();
            var trackA = TestEntities.Track(user, "Track A", durationSeconds: 200);
            var trackB = TestEntities.Track(user, "Track B", durationSeconds: 100);
            await SeedAsync(
                user, trackA, trackB,
                TestEntities.ListeningHistory(user.Id, trackA.Id, TestClock.Now.AddDays(-1)),
                TestEntities.ListeningHistory(user.Id, trackA.Id, TestClock.Now.AddHours(-1)),
                TestEntities.ListeningHistory(user.Id, trackB.Id, TestClock.Now),
                TestEntities.ListeningHistory(user.Id, trackB.Id, TestClock.Now.AddDays(-10)));

            var result = await GetStatsAsync(user.Id);

            Assert.Equal(2, result.TracksThisWeek);
            Assert.Equal(500, result.SecondsThisWeek);
        }

        [Fact]
        public async Task Handle_PlayedSeconds_SumsPlayedTimeInsteadOfDuration()
        {
            var user = TestEntities.User();
            var track = TestEntities.Track(user, durationSeconds: 200);
            await SeedAsync(
                user, track,
                TestEntities.ListeningHistory(user.Id, track.Id, playedSeconds: 200),
                TestEntities.ListeningHistory(user.Id, track.Id, playedSeconds: 12, isCounted: false));

            var result = await GetStatsAsync(user.Id);

            Assert.Equal(212, result.SecondsThisWeek);
        }

        [Fact]
        public async Task Handle_UncountedListens_AreExcludedFromTracksAndStreak()
        {
            var user = TestEntities.User();
            var track = TestEntities.Track(user);
            await SeedAsync(
                user, track,
                TestEntities.ListeningHistory(user.Id, track.Id, playedSeconds: 3, isCounted: false));

            var result = await GetStatsAsync(user.Id);

            Assert.Equal(0, result.TracksThisWeek);
            Assert.Equal(0, result.StreakDays);
            Assert.Equal(3, result.SecondsThisWeek);
        }

        [Fact]
        public async Task Handle_ListenedTodayAndYesterday_StreakIsTwo()
        {
            var user = TestEntities.User();
            var track = TestEntities.Track(user);
            await SeedAsync(
                user, track,
                TestEntities.ListeningHistory(user.Id, track.Id, TestClock.Now),
                TestEntities.ListeningHistory(user.Id, track.Id, TestClock.Now.AddDays(-1)));

            var result = await GetStatsAsync(user.Id);

            Assert.Equal(2, result.StreakDays);
        }

        [Fact]
        public async Task Handle_GapBeforeToday_StopsStreakAtGap()
        {
            var user = TestEntities.User();
            var track = TestEntities.Track(user);
            await SeedAsync(
                user, track,
                TestEntities.ListeningHistory(user.Id, track.Id, TestClock.Now),
                TestEntities.ListeningHistory(user.Id, track.Id, TestClock.Now.AddDays(-2)));

            var result = await GetStatsAsync(user.Id);

            Assert.Equal(1, result.StreakDays);
        }

        [Theory]
        [InlineData(GetListeningStatsQueryHandler.StreakBlockDays - 1)]
        [InlineData(GetListeningStatsQueryHandler.StreakBlockDays)]
        [InlineData((2 * GetListeningStatsQueryHandler.StreakBlockDays) + 1)]
        public async Task Handle_LongStreak_CountsEveryDayUntilTheGap(int streakDays)
        {
            var user = TestEntities.User();
            var track = TestEntities.Track(user);
            var listens = Enumerable.Range(0, streakDays)
                .Append(streakDays + 1)
                .Select(daysAgo => TestEntities.ListeningHistory(user.Id, track.Id, TestClock.Now.AddDays(-daysAgo)));
            await SeedAsync([user, track, .. listens]);

            var result = await GetStatsAsync(user.Id);

            Assert.Equal(streakDays, result.StreakDays);
        }

        [Fact]
        public async Task Handle_NoListenToday_StreakIsZero()
        {
            var user = TestEntities.User();
            var track = TestEntities.Track(user);
            await SeedAsync(
                user, track,
                TestEntities.ListeningHistory(user.Id, track.Id, TestClock.Now.AddDays(-1)));

            var result = await GetStatsAsync(user.Id);

            Assert.Equal(0, result.StreakDays);
        }

        [Fact]
        public async Task Handle_AnotherUser_ReturnsForbidden()
        {
            var result = await CreateHandler().Handle(
                new GetListeningStatsQuery(ViewerId: 2, UserId: 1),
                TestContext.Current.CancellationToken);

            result.AssertError<Forbidden>();
        }
    }
}
