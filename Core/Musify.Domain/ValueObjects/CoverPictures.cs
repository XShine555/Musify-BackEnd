using System.ComponentModel.DataAnnotations;

namespace Musify.Domain.ValueObjects
{
    public class CoverPictures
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

        /// <summary>Pictures of a new resource. The sizes get their own names when the worker creates them.</summary>
        public static CoverPictures CreateUnprocessed(string originalName, string originalKey) => new CoverPictures
        {
            OriginalName = originalName,
            OriginalKey = originalKey,
            SmallName = originalName,
            MediumName = originalName,
            LargeName = originalName
        };
    }
}
