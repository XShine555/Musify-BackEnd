using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Musify.Domain.Abstractions;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Domain.Entities.Mixes
{
#pragma warning disable CS8618
    [Table("Mixes")]
    public class Mix : IAuditable
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public required long UserId { get; set; }

        [Required]
        public required MixKind Kind { get; set; }

        // Clients choose the text from Kind. Title and Subtitle remain for the versions that do not read it.
        [Required]
        [MaxLength(100)]
        public required string Title { get; set; }

        [MaxLength(256)]
        public string? Subtitle { get; set; }

        [Required]
        public int Position { get; set; } = 0;

        [Required]
        public DateTime CreatedAt { get; set; }

        [Required]
        public DateTime UpdatedAt { get; set; }

        [ForeignKey(nameof(UserId))]
        public User User { get; set; }

        public ICollection<MixItem> Items { get; set; } = new List<MixItem>();
    }
}
