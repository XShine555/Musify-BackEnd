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

        [Required]
        public bool IsAutoplayEnabled { get; set; } = true;

        public Guid? ActiveDeviceId { get; set; }

        [Required]
        public DateTime UpdatedAt { get; set; }

        [Required]
        public double PositionSeconds { get; set; }

        [Required]
        public bool IsPlaying { get; set; }

        public void EnsureValidState()
        {
            if (Version < 0)
                throw new InvalidOperationException("Playback session version cannot be negative.");

            if (PositionRevision < 0)
            {
                throw new InvalidOperationException("Playback position revision cannot be negative.");
            }

            if (!double.IsFinite(PositionSeconds) || PositionSeconds < 0)
            {
                throw new InvalidOperationException("Playback position must be finite and nonnegative.");
            }

            if (CurrentEntryId == null && IsPlaying)
            {
                throw new InvalidOperationException("Playback cannot be active without a current queue entry.");
            }
        }
    }
}
