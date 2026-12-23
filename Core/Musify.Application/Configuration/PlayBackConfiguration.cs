using System.ComponentModel.DataAnnotations;

namespace Musify.Application.Configuration
{
    public sealed class PlayBackConfiguration
    {
        public const string SectionName = "PlayBack";

        [Range(1, int.MaxValue - 1)]
        public int MaximumItems { get; set; }

        public bool AllowAnonymousListening { get; set; }

        [Range(0, 3600)]
        public int AnonymousFragmentSeconds { get; set; }

        [Range(1, int.MaxValue)]
        public int EstimatedAudioBytesPerSecond { get; set; } = 16_000;

        [Range(5, 3600)]
        public int DevicePresenceSeconds { get; set; } = 45;

        public bool AutoplayEnabled { get; set; } = true;

        [Range(1, 100)]
        public int AutoplayBatchSize { get; set; } = 20;

        [Range(1, 100)]
        public int AutoplayLowWaterMark { get; set; } = 10;
    }
}
