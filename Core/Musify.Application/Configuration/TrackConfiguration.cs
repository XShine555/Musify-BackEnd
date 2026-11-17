using System.ComponentModel.DataAnnotations;
using Musify.Application.Shared;

namespace Musify.Application.Configuration
{
    public class TrackConfiguration
    {
        public const string SectionName = "Track";

        [Required]
        public TrackRoutes Routes { get; set; } = new TrackRoutes();

        [Required]
        public TrackPicturesSizes PicturesSizes { get; set; } = new TrackPicturesSizes();
    }
}
