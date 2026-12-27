using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Application.PlayBack.Models.Settings
{
    public sealed record RepeatPlayBackSetting(
        PlayBackRepeatMode Repeat) : PlayBackSetting;
}
