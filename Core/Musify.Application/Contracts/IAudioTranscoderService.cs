namespace Musify.Application.Contracts
{
    public interface IAudioTranscoderService
    {
        Task<AudioTranscodeResult> TranscodeToAudioFilesAsync(
            string sourceFilePath,
            string destinationPath,
            CancellationToken cancellationToken);
    }
}
