using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Musify.Domain.Abstractions;

namespace Musify.Domain.Entities.PlayBack
{
    [Table("PlayBackCommandReceipts")]
    public class PlayBackCommandReceipt : IAuditable
    {
        [Key]
        public required string Id { get; set; }

        [Required]
        [Column("Fingerprint")]
        public required string FingerPrint { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Required]
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
