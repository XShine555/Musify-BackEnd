using Musify.Application.Contracts;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.Entities.PlayBack;
using Musify.Domain.ValueObjects.PlayBack;
using NSubstitute;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class PlayBackStateTests
    {
        [Fact]
        public void PersistingAnUntouchedState_IsRejectedBeforeChangingTheSession()
        {
            var store = new PlayBackStateStore(Substitute.For<IDatabase>());
            var session = new PlayBackSession { UserId = 1, Version = 3 };

            Assert.Throws<InvalidOperationException>(() => store.UpdateSession(session, new PlayBackState()));
            Assert.Equal(3, session.Version);
        }

        [Fact]
        public void EmptyState_HasNoUpdateTimestamp()
        {
            var state = new PlayBackState();

            Assert.Null(state.UpdatedAt);
        }

        [Fact]
        public void Command_EstablishesTimestamp_AndPlayingProgressUsesTheLastUpdate()
        {
            var queue = new PlayBackQueue(TestConfigurations.PlayBack());
            var deviceId = Guid.NewGuid();
            var entry = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            var state = new PlayBackState
            {
                Items = [entry],
                CurrentEntryId = entry.Id,
                ActiveDeviceId = deviceId,
                IsPlaying = true,
                PositionSeconds = 10
            };
            var now = new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc);
            var pause = new PlayBackCommand(Guid.NewGuid(), 0, deviceId,
                new SetPlayingPlayBackOperation(entry.Id, IsPlaying: false));

            queue.Apply(state, pause, [], now, isActiveDeviceOnline: false).AssertSuccess();
            Assert.Equal(now, state.UpdatedAt);
            Assert.Equal(10, state.PositionSeconds);

            var resume = new PlayBackCommand(Guid.NewGuid(), 0, deviceId,
                new SetPlayingPlayBackOperation(entry.Id, IsPlaying: true));
            queue.Apply(state, resume, [], now.AddSeconds(5), isActiveDeviceOnline: false).AssertSuccess();
            queue.Apply(state, pause, [], now.AddSeconds(12), isActiveDeviceOnline: false).AssertSuccess();
            Assert.Equal(17, state.PositionSeconds);
        }
    }
}
