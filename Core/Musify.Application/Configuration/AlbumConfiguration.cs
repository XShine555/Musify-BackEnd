using System.ComponentModel.DataAnnotations;

namespace Musify.Application.Configuration
{
    public class AlbumConfiguration
    {
        public const string SectionName = "Album";

        [Required]
        public AlbumRoutes Routes { get; set; } = new AlbumRoutes();

        [Required]
        public PictureSizes PicturesSizes { get; set; } = new PictureSizes();
    }
}
