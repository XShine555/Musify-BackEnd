using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Musify.Domain.Abstractions;
using Musify.Domain.Entities.Listening;
using Musify.Domain.Entities.PlayLists;
using Musify.Domain.ValueObjects;

namespace Musify.Domain.Entities.Users
{
    [Table("User")]
    public class User : IAuditable
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public required long Id { get; set; }

        [Required]
        [MaxLength(UserFieldLimits.NameMaxLength)]
        public required string Name { get; set; }

        [Required]
        [MaxLength(UserFieldLimits.NameMaxLength)]
        public required string NormalizedName { get; set; }

        [MaxLength(UserFieldLimits.NameMaxLength)]
        public string? FirstName { get; set; }

        [MaxLength(UserFieldLimits.NameMaxLength)]
        public string? SecondName { get; set; }

        [MaxLength(UserFieldLimits.ProfilePictureUrlMaxLength)]
        public string? ProfilePictureUrl { get; set; }

        [Required]
        public UserRole Role { get; set; } = UserRole.Unknown;

        [Required]
        public DateTime CreatedAt { get; set; }

        [Required]
        public DateTime UpdatedAt { get; set; }

        public ICollection<UserHasTrack> UserTracks { get; set; } = new List<UserHasTrack>();

        public ICollection<PlayList> PlayLists { get; set; } = new List<PlayList>();

        public ICollection<ListeningHistory> ListeningHistories { get; set; } = new List<ListeningHistory>();
    }
}
