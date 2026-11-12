using Musify.Domain.Entities.PlayBack;
using Xunit;

namespace Musify.Domain.Tests.Entities.PlayBack
{
    public sealed class PlayBackSessionTests
    {
        [Theory]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void EnsureValidState_RejectsInvalidPosition(double positionSeconds)
        {
            var session = new PlayBackSession
            {
                PositionSeconds = positionSeconds
            };

            Assert.Throws<InvalidOperationException>(() => session.EnsureValidState());
        }

        [Fact]
        public void EnsureValidState_RejectsPlayingWithoutCurrentEntry()
        {
            var session = new PlayBackSession
            {
                IsPlaying = true
            };

            Assert.Throws<InvalidOperationException>(() => session.EnsureValidState());
        }

        [Fact]
        public void EnsureValidState_AcceptsPausedSessionWithoutCurrentEntry()
        {
            var session = new PlayBackSession();

            session.EnsureValidState();
        }
    }
}
