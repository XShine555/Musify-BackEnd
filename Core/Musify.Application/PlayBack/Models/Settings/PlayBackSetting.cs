using Musify.Application.PlayBack.Models.Enums;

namespace Musify.Application.PlayBack.Models.Settings
{
    public abstract record PlayBackSetting
    {
        public abstract PlayBackSettingType Type { get; }
    }
}
