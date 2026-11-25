using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Domain.Entities.Notifications
{
#pragma warning disable CS8618
    [Table("Notifications")]
    public class Notification
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public required long RecipientUserId { get; set; }

        [ForeignKey(nameof(RecipientUserId))]
        public User Recipient { get; set; }

        [Required]
        public required NotificationType Type { get; set; }

        [Required]
        public required long ActorUserId { get; set; }

        [ForeignKey(nameof(ActorUserId))]
        public User Actor { get; set; }

        [Required]
        public required NotificationResourceKind ResourceKind { get; set; }

        [Required]
        public required Guid ResourceId { get; set; }

        [Required]
        [MaxLength(NotificationFieldLimits.ResourceNameMaxLength)]
        public required string ResourceName { get; set; }

        [Required]
        public required DateTime CreatedAt { get; set; }

        public DateTime? ReadAt { get; set; }
    }
}
