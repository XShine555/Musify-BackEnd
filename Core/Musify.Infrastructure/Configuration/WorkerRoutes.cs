using System.ComponentModel.DataAnnotations;

namespace Musify.Infrastructure.Configuration
{
    public class WorkerRoutes
    {
        [Required]
        public string TemporaryFilesDirectory { get; set; } = Path.GetTempPath();
    }
}
