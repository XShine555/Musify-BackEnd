using System.ComponentModel.DataAnnotations;

namespace Musify.Application.Configuration
{
    public class AlbumRoutes : PictureRoutes
    {
        [Required]
        public string ParentFolders { get; set; } = "Albums";

        protected override string ResourceFolder => ParentFolders;
    }
}
