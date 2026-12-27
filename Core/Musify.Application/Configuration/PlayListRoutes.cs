using System.ComponentModel.DataAnnotations;

namespace Musify.Application.Configuration
{
    public class PlayListRoutes : PictureRoutes
    {
        [Required]
        public string ParentFolders { get; set; } = "PlayLists";

        protected override string ResourceFolder => ParentFolders;
    }
}
