using System.ComponentModel.DataAnnotations;

namespace Musify.Application.Configuration
{
    public class TrackConfiguration
    {
        public const string SectionName = "Track";

        [Required]
        public TrackRoutes Routes { get; set; } = new TrackRoutes();

        [Required]
        public PictureSizes PicturesSizes { get; set; } = new PictureSizes();
    }
}
