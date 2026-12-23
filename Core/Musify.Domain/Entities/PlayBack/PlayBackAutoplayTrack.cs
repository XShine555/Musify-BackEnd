using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Musify.Domain.Entities.PlayBack
{
    [Table("PlayBackAutoplayTracks")]
    public class PlayBackAutoplayTrack
    {
        [Required]
        public long UserId { get; set; }

        [Required]
        public Guid TrackId { get; set; }

        [Required]
        public long Sequence { get; set; }
    }
}
