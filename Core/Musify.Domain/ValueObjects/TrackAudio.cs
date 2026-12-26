using System.Diagnostics.CodeAnalysis;

namespace Musify.Domain.ValueObjects
{
#pragma warning disable CS8618
    public class TrackAudio
    {
        public string? OriginalName { get; set; }

        /// <summary>Storage key of the original file. Null in rows from before it was stored.</summary>
        public string? OriginalKey { get; set; }

        public string? FolderName { get; set; }

        public ProcessingStatus TranscodeStatus { get; set; } = ProcessingStatus.Pending;

        public bool DownloadRequested { get; set; }

        public int RetryCount { get; set; }

        public DateTime? LastRetryAt { get; set; }

        [MemberNotNullWhen(returnValue: true, nameof(FolderName))]
        public bool IsProcessed => TranscodeStatus == ProcessingStatus.Completed;

        public bool IsInProgress => TranscodeStatus == ProcessingStatus.Pending
            || TranscodeStatus == ProcessingStatus.Processing;
    }
}
