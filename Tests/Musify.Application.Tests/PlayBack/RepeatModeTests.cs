using System.Text.Json;
using Musify.Application.PlayBack.Models;
using Musify.Application.PlayBack.Models.Enums;
using Musify.Application.PlayBack.Models.Operations;
using Musify.Application.PlayBack.Models.Settings;
using Musify.Application.PlayBack.Services;
using Xunit;

namespace Musify.Application.Tests.PlayBack
{
    public sealed class RepeatModeTests
    {
        [Theory]
        [InlineData("\"Off\"", RepeatMode.Off) ]
        [InlineData("\"Track\"", RepeatMode.Track) ]
        public void Serialization_PreservesSupportedStringValues(string json, RepeatMode expected)
        {
            Assert.Equal(expected, JsonSerializer.Deserialize<RepeatMode>(json));
            Assert.Equal(json, JsonSerializer.Serialize(expected));
        }

        [Theory]
        [InlineData("\"Queue\"") ]
        [InlineData("\"Unknown\"") ]
        [InlineData("0") ]
        [InlineData("1") ]
        [InlineData("99") ]
        public void Deserialization_RejectsQueueRepeatAndNumericValues(string json)
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<RepeatMode>(json));
        }

        [Fact]
        public void Off_StopsAtTheEnd_AndTrack_RestartsOnlyTheCurrentEntry()
        {
            var deviceId = Guid.NewGuid();
            var entry = new QueueEntry(Guid.NewGuid(), Guid.NewGuid(), null, 0, PlayBackContextType.Track);
            var state = new PlayBackState
            {
                Items = [entry],
                CurrentEntryId = entry.Id,
                ActiveDeviceId = deviceId,
                IsPlaying = true,
                Repeat = RepeatMode.Off
            };

            var ended = new PlayBackCommand(Guid.NewGuid(), 0, deviceId, new EndedPlayBackOperation(entry.Id));

            Assert.False(PlayBackQueue.Apply(state, ended, [], DateTime.UtcNow).IsError);
            Assert.False(state.IsPlaying);

            state.IsPlaying = true;
            state.Repeat = RepeatMode.Track;
            state.PositionSeconds = 100;

            Assert.False(PlayBackQueue.Apply(state, ended, [], DateTime.UtcNow).IsError);
            Assert.True(state.IsPlaying);
            Assert.Equal(entry.Id, state.CurrentEntryId);
            Assert.Equal(0, state.PositionSeconds);
        }

        [Fact]
        public void Settings_RejectUndefinedEnum_AndShuffleDoesNotChangeRepeat()
        {
            var deviceId = Guid.NewGuid();
            var state = new PlayBackState { ActiveDeviceId = deviceId, Repeat = RepeatMode.Track };
            var settings = new PlayBackCommand(Guid.NewGuid(), 0, deviceId,
                new SettingsPlayBackOperation([new ShufflePlayBackSetting(Shuffle: true) ]));

            var invalid = PlayBackQueue.Apply(state, settings with
            {
                Operation = new SettingsPlayBackOperation([new RepeatPlayBackSetting((RepeatMode)99) ])
            }, [], DateTime.UtcNow);
            Assert.True(invalid.IsError);
            Assert.Equal(RepeatMode.Track, state.Repeat);

            Assert.False(PlayBackQueue.Apply(state, settings, [], DateTime.UtcNow).IsError);
            Assert.Equal(RepeatMode.Track, state.Repeat);
        }
    }
}
