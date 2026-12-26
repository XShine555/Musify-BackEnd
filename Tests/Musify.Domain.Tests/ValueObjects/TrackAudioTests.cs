using Musify.Domain.ValueObjects;
using Xunit;

namespace Musify.Domain.Tests.ValueObjects
{
    public sealed class TrackAudioTests
    {
        [Theory]
        [InlineData(ProcessingStatus.Pending, false, true)]
        [InlineData(ProcessingStatus.Processing, false, true)]
        [InlineData(ProcessingStatus.Completed, true, false)]
        [InlineData(ProcessingStatus.Failed, false, false)]
        public void ComputedFlags_ReflectTranscodeStatus(
            ProcessingStatus status, bool expectedProcessed, bool expectedInProgress)
        {
            var audio = new TrackAudio { TranscodeStatus = status };

            Assert.Equal(expectedProcessed, audio.IsProcessed);
            Assert.Equal(expectedInProgress, audio.IsInProgress);
        }
    }
}
