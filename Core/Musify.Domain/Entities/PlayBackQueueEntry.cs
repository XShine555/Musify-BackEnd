using System.ComponentModel.DataAnnotations;

namespace Musify.Domain.Entities
{
    public class PlayBackQueueEntry
    {
        [Key]
        public Guid Id { get; set; }

        public long UserId { get; set; }

        public Guid TrackId { get; set; }

        public Guid? SourceItemId { get; set; }

        public long OriginalOrder { get; set; }

        public PlayBackEntryOrigin Origin { get; set; }

        public bool IsPriority { get; set; }

        public int Position { get; set; }
    }
}
