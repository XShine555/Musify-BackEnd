using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Musify.Infrastructure.Jobs
{
    [Table("DailyJobRuns")]
    public class DailyJobRun
    {
        [Key]
        [MaxLength(64)]
        public required string Name { get; set; }

        /// <summary>The scheduled time of the last completed run, not the time it ran. Null before the first one.</summary>
        public DateTime? LastScheduledAt { get; set; }
    }
}
