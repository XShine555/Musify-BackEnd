using System.ComponentModel.DataAnnotations;

namespace Musify.Infrastructure.Configuration
{
    public class AudioConfiguration
    {
        public const string SectionName = "AudioTranscoder";

        [Required]
        public TimeSpan TranscodingTimeout { get; set; } = TimeSpan.FromMinutes(5);

        [Required]
        public FfmpegConfiguration Ffmpeg { get; set; } = new FfmpegConfiguration();
    }
}
