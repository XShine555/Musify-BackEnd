using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Musify.Domain.Abstractions;
using Musify.Domain.Entities.Users;
using Musify.Domain.ValueObjects;

namespace Musify.Domain.Entities.PlayLists
{
#pragma warning disable CS8618
    [Table("PlayLists")]
    public class PlayList : IAuditable
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public required long UserId { get; set; }

        [Required]
        [MaxLength(50)]
        public required string Name { get; set; }

        [Required]
        [MaxLength(50)]
        public required string NormalizedName { get; set; }

        [MaxLength(256)]
        public string? Description { get; set; }

        public PlayListPictures? Pictures { get; set; }

        [Required]
        public LifeCycleStatus LifeCycleStatus { get; set; } = LifeCycleStatus.Active;

        [Required]
        public PlaylistVisibility Visibility { get; set; } = PlaylistVisibility.Private;

        /// <summary>When an administrator chose this playlist for Home. Null for every other playlist.</summary>
        public DateTime? FeaturedAt { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; }

        [Required]
        public DateTime UpdatedAt { get; set; }

        [ForeignKey(nameof(UserId))]
        public User User { get; set; }

        public ICollection<PlayListHasTrack> PlayListTracks { get; set; } = new List<PlayListHasTrack>();

        public ICollection<PlayListCoAuthor> CoAuthors { get; set; } = new List<PlayListCoAuthor>();
    }
}
