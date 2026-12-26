using System.Diagnostics.CodeAnalysis;

namespace Musify.Domain.ValueObjects
{
#pragma warning disable CS8618
    public class TrackPictures
    {
        public string? OriginalName { get; set; }

        /// <summary>Storage key of the original file. Null in rows from before it was stored.</summary>
        public string? OriginalKey { get; set; }

        public string? SmallName { get; set; }

        public string? MediumName { get; set; }

        public string? LargeName { get; set; }

        public ProcessingStatus ProcessingStatus { get; set; } = ProcessingStatus.Pending;

        [MemberNotNullWhen(returnValue: true, nameof(SmallName))]
        [MemberNotNullWhen(returnValue: true, nameof(MediumName))]
        [MemberNotNullWhen(returnValue: true, nameof(LargeName))]
        public bool IsProcessed => ProcessingStatus == ProcessingStatus.Completed;
    }
}
