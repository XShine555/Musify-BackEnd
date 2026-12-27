using Musify.Api.DataTransferObjects.PlayBack.Settings;

namespace Musify.Api.DataTransferObjects.PlayBack.Operations
{
    public sealed record SettingsPlayBackOperationRequest(IReadOnlyList<PlayBackSettingRequest> Changes) : PlayBackOperationRequest;
}
