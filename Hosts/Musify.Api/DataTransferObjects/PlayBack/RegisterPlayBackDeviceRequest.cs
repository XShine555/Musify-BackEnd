using System.Text.Json.Serialization;
using Musify.Api.Serialization;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Api.DataTransferObjects.PlayBack
{
    public sealed record RegisterPlayBackDeviceRequest(
        Guid DeviceId,
        string Name,
        [property: JsonConverter(typeof(StrictStringEnumConverter<PlayBackDeviceType>))] PlayBackDeviceType Type);
}
