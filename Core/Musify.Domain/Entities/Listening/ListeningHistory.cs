using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using Musify.Domain.Entities.Tracks;
using Musify.Domain.Entities.Users;

namespace Musify.Domain.Entities.Listening
{
#pragma warning disable CS8618
    [Table("ListeningHistory")]
    public class ListeningHistory
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public required long UserId { get; set; }

        [Required]
        public required Guid TrackId { get; set; }

        [Required]
        public DateTime ListenedAt { get; set; } = DateTime.UtcNow;

        public double? PlayedSeconds { get; set; }

        public DateTime? LastProgressAt { get; set; }

        [Required]
        public bool IsCounted { get; set; }

        [ForeignKey(nameof(UserId) )]
        public User User { get; set; }

        [ForeignKey(nameof(TrackId))]
        public Track Track { get; set; }
    }
}