using System.Text.Json.Serialization;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Settings
{
    public sealed record ShufflePlayBackSettingRequest(bool Shuffle) : PlayBackSettingRequest
    {
        [JsonIgnore]
        public override PlayBackSettingType Type => PlayBackSettingType.Shuffle;
    }
}
