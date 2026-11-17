using System.Text.Json;
using Musify.Api.DataTransferObjects.PlayBack;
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


        [Theory]
        [InlineData("\"Web\"", PlayBackDeviceType.Web) ]
        [InlineData("\"Desktop\"", PlayBackDeviceType.Desktop) ]
        [InlineData("\"Mobile\"", PlayBackDeviceType.Mobile) ]
        public void DeviceType_UsesStringValuesOnTheWire(string json, PlayBackDeviceType expected)
        {
            var request = JsonSerializer.Deserialize<RegisterPlayBackDeviceRequest>(
                "{\"DeviceId\":\"11111111-1111-4111-8111-111111111111\",\"Name\":\"Chrome\",\"Type\":" + json + "}");

            Assert.NotNull(request);
            Assert.Equal(expected, request.Type);
            Assert.Contains("\"Type\":" + json, JsonSerializer.Serialize(new PlayBackDeviceResponse(Guid.NewGuid(), "Chrome", expected, IsActive: false)));
        }

        [Theory]
        [InlineData("0") ]
        [InlineData("1") ]
        [InlineData("\"Unknown\"") ]
        public void DeviceType_RejectsNumericAndUnknownValues(string json)
        {
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<RegisterPlayBackDeviceRequest>(
                "{\"DeviceId\":\"11111111-1111-4111-8111-111111111111\",\"Name\":\"Chrome\",\"Type\":" + json + "}"));
        }
    }
}
