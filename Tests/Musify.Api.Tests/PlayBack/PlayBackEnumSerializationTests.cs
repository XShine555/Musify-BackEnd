using System.Text.Json;
using Musify.Api.DataTransferObjects.PlayBack.Settings;
using Musify.Domain.ValueObjects.PlayBack;
using Xunit;

namespace Musify.Api.Tests.PlayBack
{
    public sealed class PlayBackEnumSerializationTests
    {
        [Theory]
        [InlineData("\"Off\"", PlayBackRepeatMode.Off) ]
        [InlineData("\"Track\"", PlayBackRepeatMode.Track) ]
        public void Serialization_PreservesSupportedStringValues(string json, PlayBackRepeatMode expected)
        {
            var setting = JsonSerializer.Deserialize<RepeatPlayBackSettingRequest>("{\"Repeat\":" + json + "}");
            Assert.Equal(new RepeatPlayBackSettingRequest(expected), setting);
            Assert.Equal("{\"Repeat\":" + json + "}", JsonSerializer.Serialize(setting));
        }

        [Theory]
        [InlineData("\"Queue\"") ]
        [InlineData("\"Unknown\"") ]
        [InlineData("0") ]
        [InlineData("1") ]
        [InlineData("99") ]
        public void Deserialization_RejectsQueueRepeatAndNumericValues(string json)
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<RepeatPlayBackSettingRequest>("{\"Repeat\":" + json + "}"));
        }

    }
}
