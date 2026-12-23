using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Settings
{
    public sealed record AutoplayPlayBackSettingRequest(bool Autoplay) : PlayBackSettingRequest
    {
        [JsonIgnore]
        public override PlayBackSettingType Type => PlayBackSettingType.Autoplay;
    }
}
