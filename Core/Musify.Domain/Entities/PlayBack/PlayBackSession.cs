using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Musify.Domain.ValueObjects.PlayBack;

namespace Musify.Domain.Entities.PlayBack
{
    [Table("PlayBackSessions")]
    public class PlayBackSession
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public long UserId { get; set; }

        [Required]
        [ConcurrencyCheck]
        public long Version { get; set; }

        public long PositionRevision { get; set; }

        public Guid? CurrentEntryId { get; set; }

        [Required]
        public PlayBackContextKind ContextType { get; set; } = PlayBackContextKind.None;

        public Guid? ContextId { get; set; }

        [Required]
        public PlayBackLibrarySort ContextLibrarySort { get; set; } = PlayBackLibrarySort.None;

        [Required]
        public bool Shuffle { get; set; }

        [Required]
        public PlayBackRepeatMode Repeat { get; set; }

        public Guid? ActiveDeviceId { get; set; }

        [Required]
        public DateTime UpdatedAt { get; set; }

        [Required]
        public double PositionSeconds { get; set; }

        [Required]
        public bool IsPlaying { get; set; }
    }
}
