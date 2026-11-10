using MassTransit;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Infrastructure.MassTransit.Arguments;
using Musify.Infrastructure.MassTransit.Logs;

namespace Musify.Infrastructure.MassTransit.Activities.Audio
{
    internal class TranscodeAudioActivity(
        IAudioTranscoderService audioTranscoder,
        ILogger<TranscodeAudioActivity> logger)
        : IActivity<TranscodeAudioArguments, TranscodeAudioLog>
    {
        public const string ExecuteEndpointName = "transcode-audio";

        public async Task<ExecutionResult> Execute(ExecuteContext<TranscodeAudioArguments> executeContext)
        {
            var sourceFilePath = executeContext.GetVariable<string>(executeContext.Arguments.SourceFilePathVariable);
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);

            var workingDirectory = executeContext.GetVariable<string>(executeContext.Arguments.WorkingDirectoryVariable);
            ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);

            var outputDirectory = Path.Combine(workingDirectory, "transcoded");

            AudioTranscodeResult result;
            await using (var source = File.OpenRead(sourceFilePath))
            {
                result = await audioTranscoder.TranscodeToAudioFileAsync(
                    source,
                    outputDirectory,
                    executeContext.CancellationToken);
            }

            if (result.StatusCode != 0)
            {
                throw new InvalidOperationException($"ffmpeg transcoding failed with exit code {result.StatusCode}.");
            }

            return executeContext.CompletedWithVariables(
                new TranscodeAudioLog(workingDirectory),
                new Dictionary<string, object>
                {
                    [RoutingSlipVariableNames.Audio.DurationSeconds] = result.Duration.TotalSeconds,
                    [RoutingSlipVariableNames.Audio.TranscodedDirectory] = outputDirectory
                });
        }

        public Task<CompensationResult> Compensate(CompensateContext<TranscodeAudioLog> compensateContext)
        {
            try
            {
                Directory.Delete(compensateContext.Log.WorkingDirectory, recursive: true);
                return Task.FromResult(compensateContext.Compensated());
            }
            catch (DirectoryNotFoundException)
            {
                return Task.FromResult(compensateContext.Compensated());
            }
            catch (Exception exception) when (!compensateContext.CancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to compensate transcoded audio directory {WorkingDirectory}",
                    compensateContext.Log.WorkingDirectory);
                return Task.FromResult(compensateContext.Failed(exception));
            }
        }
    }
}
