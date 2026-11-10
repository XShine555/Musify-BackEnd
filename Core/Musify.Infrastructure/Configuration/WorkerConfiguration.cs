using System.ComponentModel.DataAnnotations;

namespace Musify.Infrastructure.Configuration
{
    public class WorkerConfiguration
    {
        public const string SectionName = "Workers";

        [Required]
        public WorkerRoutes Routes { get; set; } = new();

        [Range(1, 365)]
        public int PlayBackReceiptRetentionDays { get; set; } = 7;
    }
}
