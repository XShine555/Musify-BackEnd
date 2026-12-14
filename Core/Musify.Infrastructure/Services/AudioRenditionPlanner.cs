using Musify.Infrastructure.Configuration;

namespace Musify.Infrastructure.Services
{
    public static class AudioRenditionPlanner
    {
        const double MinimumQualityGain = 1.2;

        public static IReadOnlyList<AudioRendition> Plan(int? sourceBitrateKbps, FfmpegConfiguration configuration)
        {
            var availableKbps = sourceBitrateKbps ?? int.MaxValue;

            var defaultBitrateKbps = Math.Min(configuration.MediumBitrateKbps, availableKbps);
            var renditions = new List<AudioRendition>
            {
                new AudioRendition(configuration.OutputFileName, defaultBitrateKbps)
            };

            if (availableKbps > configuration.LowBitrateKbps * MinimumQualityGain)
                renditions.Add(new AudioRendition(
                    configuration.LowQualityOutputFileName,
                    configuration.LowBitrateKbps));

            if (availableKbps > configuration.MediumBitrateKbps * MinimumQualityGain)
                renditions.Add(new AudioRendition(
                    configuration.HighQualityOutputFileName,
                    Math.Min(configuration.HighBitrateKbps, availableKbps)));

            return renditions;
        }
    }
}
