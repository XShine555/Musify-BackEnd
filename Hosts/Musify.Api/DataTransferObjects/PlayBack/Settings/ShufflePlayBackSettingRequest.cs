namespace Musify.Api.DataTransferObjects.PlayBack.Settings
{
    public sealed record ShufflePlayBackSettingRequest(bool Shuffle) : PlayBackSettingRequest;
}
