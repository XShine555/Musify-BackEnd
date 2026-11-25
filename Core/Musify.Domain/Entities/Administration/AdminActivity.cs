using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Domain.Entities.Administration
{
#pragma warning disable CS8618
    [Table("AdminActivities")]
    public class AdminActivity
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public required long ActorUserId { get; set; }

        [ForeignKey(nameof(ActorUserId))]
        public User Actor { get; set; }

        [Required]
        public required AdminResourceKind ResourceKind { get; set; }

        [Required]
        public required Guid ResourceId { get; set; }

        [Required]
        [MaxLength(AdminActivityFieldLimits.ResourceNameMaxLength)]
        public required string ResourceName { get; set; }

        [Required]
        public required AdminChange Change { get; set; }

        [Required]
        [MaxLength(AdminActivityFieldLimits.ReasonMaxLength)]
        public required string Reason { get; set; }

        [Required]
        public required DateTime OccurredAt { get; set; }
    }
}
