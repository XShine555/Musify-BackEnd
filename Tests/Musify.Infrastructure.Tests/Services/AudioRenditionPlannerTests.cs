using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Services;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    public sealed class AudioRenditionPlannerTests
    {
        [Theory]
        [InlineData(48, "audio.m4a:48")]
        [InlineData(64, "audio.m4a:64")]
        [InlineData(96, "audio.m4a:96 audio-low.m4a:64")]
        [InlineData(128, "audio.m4a:128 audio-low.m4a:64")]
        [InlineData(130, "audio.m4a:128 audio-low.m4a:64")]
        [InlineData(192, "audio.m4a:128 audio-low.m4a:64 audio-high.m4a:192")]
        [InlineData(1411, "audio.m4a:128 audio-low.m4a:64 audio-high.m4a:256")]
        [InlineData(null, "audio.m4a:128 audio-low.m4a:64 audio-high.m4a:256")]
        public void Plan_OnlyGeneratesQualitiesTheSourceCanFill(int? sourceBitrateKbps, string expected)
        {
            var renditions = AudioRenditionPlanner.Plan(sourceBitrateKbps, new FfmpegConfiguration());

            Assert.Equal(expected, string.Join(' ', renditions.Select(rendition =>
                $"{rendition.FileName}:{rendition.BitrateKbps}")));
        }
    }
}
