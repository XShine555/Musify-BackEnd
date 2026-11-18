using System.Text.Json.Serialization;
using Musify.Api.DataTransferObjects.PlayBack.Settings;
using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record SettingsPlayBackOperationRequest(IReadOnlyList<PlayBackSettingRequest> Changes) : PlayBackOperationRequest
    {
        [JsonIgnore]
        public override PlayBackCommandType Type => PlayBackCommandType.Settings;
    }
}
