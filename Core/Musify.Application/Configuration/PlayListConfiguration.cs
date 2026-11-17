using System.ComponentModel.DataAnnotations;
using Musify.Application.Shared;

namespace Musify.Application.Configuration
{
    public class PlayListConfiguration
    {
        public const string SectionName = "PlayList";

        [Required]
        public PlayListRoutes Routes { get; set; } = new PlayListRoutes();

        [Required]
        public PlayListPicturesSizes PicturesSizes { get; set; } = new PlayListPicturesSizes();
    }
}
