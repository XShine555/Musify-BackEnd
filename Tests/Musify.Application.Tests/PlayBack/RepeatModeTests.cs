using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Responses;
using Musify.Application.PlayBack.Services;
using Musify.Application.Tests.TestSupport;
using Musify.Domain.ValueObjects.PlayBack;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class RepeatModeTests
    {
        readonly PlayBackQueue _queue = new PlayBackQueue(TestConfigurations.PlayBack());

        [Fact]
        public void Off_StopsAtTheEnd_AndTrack_RestartsOnlyTheCurrentEntry()
        {
            var deviceId = Guid.NewGuid();
            var entry = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackEntryOrigin.Track);
            var state = new PlayBackState
            {
                Items = [entry],
                CurrentEntryId = entry.Id,
                ActiveDeviceId = deviceId,
                IsPlaying = true,
                Repeat = PlayBackRepeatMode.Off
            };

            var ended = new PlayBackCommand(Guid.NewGuid(), 0, deviceId, new EndedPlayBackOperation(entry.Id));

            _queue.Apply(state, ended, [], TestClock.Now, isActiveDeviceOnline: false).AssertSuccess();
            Assert.False(state.IsPlaying);

            state.IsPlaying = true;
            state.Repeat = PlayBackRepeatMode.Track;
            state.PositionSeconds = 100;

            _queue.Apply(state, ended, [], TestClock.Now, isActiveDeviceOnline: false).AssertSuccess();
            Assert.True(state.IsPlaying);
            Assert.Equal(entry.Id, state.CurrentEntryId);
            Assert.Equal(0, state.PositionSeconds);
        }

        [Fact]
        public void Settings_ShuffleDoesNotChangeRepeat()
        {
            var deviceId = Guid.NewGuid();
            var state = new PlayBackState { ActiveDeviceId = deviceId, Repeat = PlayBackRepeatMode.Track };
            var settings = new PlayBackCommand(Guid.NewGuid(), 0, deviceId,
                new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true)]));

            _queue.Apply(state, settings, [], TestClock.Now, isActiveDeviceOnline: false).AssertSuccess();
            Assert.Equal(PlayBackRepeatMode.Track, state.Repeat);
        }
    }
}
