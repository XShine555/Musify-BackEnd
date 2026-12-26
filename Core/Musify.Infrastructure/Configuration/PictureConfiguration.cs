using System.ComponentModel.DataAnnotations;

namespace Musify.Infrastructure.Configuration
{
    public sealed class PictureConfiguration
    {
        public const string SectionName = "Picture";

        [Range(0, 100)]
        public int WebpQuality { get; set; } = 75;

        /// <summary>Width by height a picture may have. Decoding it takes four bytes of memory for each pixel.</summary>
        [Range(1, int.MaxValue)]
        public int MaximumPixels { get; set; } = 64_000_000;
    }
}
