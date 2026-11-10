using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Musify.Domain.Entities.Tracks;

namespace Musify.Domain.Entities.Albums
{
#pragma warning disable CS8618
    [Table("AlbumHasTrack")]
    public class AlbumHasTrack
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public required Guid AlbumId { get; set; }

        [Required]
        public required Guid TrackId { get; set; }

        [Required]
        public int TrackNumber { get; set; } = 1;

        [Required]
        public DateTime AddedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey(nameof(AlbumId))]
        public Album Album { get; set; }

        [ForeignKey(nameof(TrackId))]
        public Track Track { get; set; }
    }
}
