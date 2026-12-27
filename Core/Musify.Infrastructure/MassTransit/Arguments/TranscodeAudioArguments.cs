namespace Musify.Infrastructure.MassTransit.Arguments
{
    public record TranscodeAudioArguments(
        string SourceFilePathVariable,
        string WorkingDirectoryVariable);
}
