using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Musify.Domain.Entities.PlayBack
{
    [Table("PlayBackContextSelectionTracks")]
    public class PlayBackContextSelectionTrack
    {
        [Required]
        public long UserId { get; set; }

        [Required]
        public int Position { get; set; }

        [Required]
        public Guid TrackId { get; set; }
    }
}
