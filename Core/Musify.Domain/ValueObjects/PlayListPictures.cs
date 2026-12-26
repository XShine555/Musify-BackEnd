using System.ComponentModel.DataAnnotations;

namespace Musify.Domain.ValueObjects
{
    public class PlayListPictures
    {
        [Required]
        public required string OriginalName { get; set; }

        /// <summary>Storage key of the original file. Null in rows from before it was stored.</summary>
        public string? OriginalKey { get; set; }

        [Required]
        public required string SmallName { get; set; }

        [Required]
        public required string MediumName { get; set; }

        [Required]
        public required string LargeName { get; set; }
    }
}
