using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Domain.Entities.PlayLists
{
#pragma warning disable CS8618
    [Table("PlayListCoAuthors")]
    public class PlayListCoAuthor
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public required Guid PlayListId { get; set; }

        [ForeignKey(nameof(PlayListId))]
        public PlayList PlayList { get; set; }

        [Required]
        public required long UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public User User { get; set; }

        [Required]
        public required long InvitedByUserId { get; set; }

        [ForeignKey(nameof(InvitedByUserId))]
        public User InvitedByUser { get; set; }

        /// <summary>Concurrency token, so an invitation is only accepted, rejected or removed once.</summary>
        [Required, ConcurrencyCheck]
        public CoAuthorStatus Status { get; set; } = CoAuthorStatus.Pending;

        [Required]
        public required DateTime InvitedAt { get; set; }

        public DateTime? AcceptedAt { get; set; }
    }
}
