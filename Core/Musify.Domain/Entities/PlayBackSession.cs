using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Musify.Domain.Entities
{
    public class PlayBackSession
    {
        [Key, DatabaseGenerated(DatabaseGeneratedOption.None) ]
        public long UserId { get; set; }

        [ConcurrencyCheck]
        public long Version { get; set; }

        public Guid? CurrentEntryId { get; set; }

        public PlayBackContextKind? ContextType { get; set; }

        public Guid? ContextId { get; set; }

        public PlayBackLibrarySort? ContextLibrarySort { get; set; }

        public bool Shuffle { get; set; }

        public PlayBackRepeatMode Repeat { get; set; }

        public Guid? ActiveDeviceId { get; set; }

        public DateTime UpdatedAt { get; set; }

        public double PositionSeconds { get; set; }

        public bool IsPlaying { get; set; }
    }
}
