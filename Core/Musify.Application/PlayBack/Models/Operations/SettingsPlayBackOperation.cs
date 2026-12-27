using Musify.Application.PlayBack.Models.Settings;

namespace Musify.Application.PlayBack.Models.Operations
{
    public sealed record SettingsPlayBackOperation(IReadOnlyList<PlayBackSetting> Changes) : PlayBackOperation;
}
