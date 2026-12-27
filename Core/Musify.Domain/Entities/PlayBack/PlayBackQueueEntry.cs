using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Domain.Entities.PlayBack
{
    [Table("PlayBackQueueEntries")]
    public class PlayBackQueueEntry
    {
        [Key]
        public Guid Id { get; set; }

        [Required]
        public long UserId { get; set; }

        [Required]
        public Guid TrackId { get; set; }

        public Guid? SourceItemId { get; set; }

        [Required]
        public long OriginalOrder { get; set; }

        [Required]
        public PlayBackEntryOrigin Origin { get; set; }

        [Required]
        public PlayBackQueueSection Section { get; set; }

        [Required]
        public bool IsPlayed { get; set; }

        [Required]
        public int Position { get; set; }
    }
}
