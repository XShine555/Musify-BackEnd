using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Musify.Domain.Entities.Administration
{
    [Table("StorageUsageSnapshots")]
    public class StorageUsageSnapshot
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public required DateTime MeasuredAt { get; set; }

        [Required]
        public required long AudioBytes { get; set; }

        [Required]
        public required long ImageBytes { get; set; }

        [Required]
        public required long MetadataBytes { get; set; }

        // Null in measurements taken before files were counted.
        public long? AudioFileCount { get; set; }

        public long? ImageFileCount { get; set; }

        public long? MetadataFileCount { get; set; }
    }
}
