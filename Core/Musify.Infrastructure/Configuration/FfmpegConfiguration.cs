using System.ComponentModel.DataAnnotations;

namespace Musify.Infrastructure.Configuration
{
    public class FfmpegConfiguration
    {
        [Required]
        public string ExecutableName { get; set; } = "ffmpeg";

        [Required]
        public string OutputFileName { get; set; } = "audio.m4a";

        [Required]
        public string LowQualityOutputFileName { get; set; } = "audio-low.m4a";

        [Required]
        public string HighQualityOutputFileName { get; set; } = "audio-high.m4a";

        [Required]
        public string AudioCodec { get; set; } = "aac";

        [Range(8, 512)]
        public int LowBitrateKbps { get; set; } = 64;

        [Range(8, 512)]
        public int MediumBitrateKbps { get; set; } = 128;

        [Range(8, 512)]
        public int HighBitrateKbps { get; set; } = 256;

        [Range(1, 8)]
        public int AudioChannels { get; set; } = 2;

        [Range(8000, 192000)]
        public int AudioSampleRate { get; set; } = 48000;

        [Required]
        public string AudioProfile { get; set; } = "aac_low";

        public string AdditionalArguments { get; set; } = string.Empty;
    }
}
