using System.ComponentModel.DataAnnotations;

namespace Musify.Infrastructure.Configuration
{
    public sealed class PictureConfiguration
    {
        public const string SectionName = "Picture";

        [Range(0, 100)]
        public int WebpQuality { get; set; } = 75;
    }
}
