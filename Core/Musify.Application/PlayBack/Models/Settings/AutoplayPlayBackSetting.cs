using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Settings
{
    public sealed record AutoplayPlayBackSetting(bool Autoplay) : PlayBackSetting
    {
        public override PlayBackSettingType Type => PlayBackSettingType.Autoplay;
    }
}
