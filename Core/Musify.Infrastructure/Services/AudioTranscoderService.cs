using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Musify.Application.Contracts;
using Musify.Infrastructure.Configuration;

namespace Musify.Infrastructure.Services
{
    public partial class AudioTranscoderService(ILogger<AudioTranscoderService> logger,
        AudioConfiguration audioConfiguration)
        : IAudioTranscoderService
    {
        record FfmpegExecutionResult(int ExitCode, string StandardOutput, string StandardError);

        const string SourceFormats = "mp3,mov,aac,wav,flac,ogg,asf,aiff,matroska";

        [GeneratedRegex(@"Duration:\s*(\d+):(\d{2}):(\d{2}(?:\.\d+)?)", RegexOptions.IgnoreCase)]
        private static partial Regex DurationRegex();

        [GeneratedRegex(@"^\s*Stream #.*?: Audio:.*?\b(\d+) kb/s", RegexOptions.Multiline)]
        private static partial Regex AudioStreamBitrateRegex();

        [GeneratedRegex(@"^\s*Duration:.*?bitrate: (\d+) kb/s", RegexOptions.Multiline)]
        private static partial Regex ContainerBitrateRegex();

        public async Task<AudioTranscodeResult> TranscodeToAudioFilesAsync(
            string sourceFilePath,
            string destinationPath,
            CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(destinationPath);

            logger.LogInformation("Starting audio transcoding for {DestinationPath}", destinationPath);

            var sourceBitrateKbps = await GetSourceBitrateKbpsAsync(sourceFilePath, destinationPath, cancellationToken);
            var renditions = AudioRenditionPlanner.Plan(sourceBitrateKbps, audioConfiguration.Ffmpeg);

            logger.LogInformation("Source bitrate is {SourceBitrateKbps} kb/s, generating {RenditionCount} renditions",
                sourceBitrateKbps, renditions.Count);

            var executionResult = await ExecuteFfmpegAsync(
                BuildAudioFileArguments(sourceFilePath, destinationPath, audioConfiguration.Ffmpeg, renditions),
                destinationPath,
                "TranscodeToAudioFiles",
                cancellationToken);

            if (executionResult.ExitCode != 0)
            {
                logger.LogError("Audio transcoding failed with exit code {ExitCode}. Output: {StandardOutput}, Error: {StandardError}",
                    executionResult.ExitCode, executionResult.StandardOutput, executionResult.StandardError);
                return new AudioTranscodeResult(executionResult.ExitCode, TimeSpan.Zero);
            }

            logger.LogInformation("Audio transcoding completed for {DestinationPath}", destinationPath);

            var outputPath = Path.Combine(destinationPath, audioConfiguration.Ffmpeg.OutputFileName);
            var duration = await GetAudioDurationAsync(outputPath, cancellationToken);
            return new AudioTranscodeResult(executionResult.ExitCode, duration);
        }

        async Task<int?> GetSourceBitrateKbpsAsync(
            string sourceFilePath,
            string workingDirectory,
            CancellationToken cancellationToken)
        {
            var executionResult = await ExecuteFfmpegAsync(
                BuildProbeSourceArguments(sourceFilePath),
                workingDirectory,
                "ProbeSourceBitrate",
                cancellationToken);

            var match = AudioStreamBitrateRegex().Match(executionResult.StandardError);
            if (!match.Success)
                match = ContainerBitrateRegex().Match(executionResult.StandardError);

            if (!match.Success)
            {
                logger.LogWarning("Could not determine the source bitrate of {SourceFilePath}", sourceFilePath);
                return null;
            }

            return int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        async Task<TimeSpan> GetAudioDurationAsync(string filePath, CancellationToken cancellationToken)
        {
            var executionResult = await ExecuteFfmpegAsync(
                BuildProbeDurationArguments(filePath),
                Path.GetDirectoryName(filePath) ?? Environment.CurrentDirectory,
                "ProbeAudioDuration",
                cancellationToken);

            var match = DurationRegex().Match(executionResult.StandardError);
            if (!match.Success)
            {
                throw new InvalidOperationException($"Could not determine audio duration for {filePath}.");
            }

            var hours = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            var minutes = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            var seconds = double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);

            return new TimeSpan(hours, minutes, 0) + TimeSpan.FromSeconds(seconds);
        }

        public async Task<bool> IsValidAudioFileAsync(string filePath, CancellationToken cancellationToken)
        {
            if (!File.Exists(filePath))
            {
                logger.LogWarning("Audio validation requested for non-existing file {FilePath}", filePath);
                return false;
            }

            try
            {
                logger.LogDebug("Validating audio file {FilePath}", filePath);

                var executionResult = await ExecuteFfmpegAsync(
                    BuildValidateAudioArguments(filePath),
                    Path.GetDirectoryName(filePath) ?? Environment.CurrentDirectory,
                    "ValidateAudioFile",
                    cancellationToken);

                var isValid = executionResult.ExitCode == 0;
                if (!isValid)
                {
                    logger.LogWarning("Audio validation failed for {FilePath}: {StandardError}", filePath, executionResult.StandardError);
                }
                else
                {
                    logger.LogDebug("Audio validation successful for {FilePath}", filePath);
                }

                return isValid;
            }
            catch (TimeoutException timeoutException)
            {
                logger.LogError(timeoutException, "Audio validation timed out for {FilePath}", filePath);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Failed to validate audio file {FilePath}", filePath);
            }

            return false;
        }

        async Task<FfmpegExecutionResult> ExecuteFfmpegAsync(
            IReadOnlyList<string> arguments,
            string workingDirectory,
            string operationName,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var executionCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            executionCancellation.CancelAfter(audioConfiguration.TranscodingTimeout);
            var executionToken = executionCancellation.Token;

            using var process = BuildProcess(arguments, workingDirectory);
            process.Start();

            logger.LogDebug("[{Operation}] ffmpeg started (PID: {ProcessId})", operationName, process.Id);

            var outputTask = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
            var errorTask = process.StandardError.ReadToEndAsync(CancellationToken.None);

            try
            {
                await process.WaitForExitAsync(executionToken);

                return new FfmpegExecutionResult(process.ExitCode, await outputTask, await errorTask);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested
                && executionCancellation.IsCancellationRequested)
            {
                throw new TimeoutException($"ffmpeg execution exceeded timeout {audioConfiguration.TranscodingTimeout}.");
            }
            finally
            {
                if (!process.HasExited)
                {
                    try
                    {
                        process.Kill(entireProcessTree: true);
                        await process.WaitForExitAsync(CancellationToken.None)
                            .WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
                    }
                    catch (Exception exception)
                    {
                        logger.LogWarning(exception, "Failed to stop ffmpeg process {ProcessId}", process.Id);
                    }
                }

                try
                {
                    await Task.WhenAll(outputTask, errorTask)
                        .WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
                }
                catch (Exception exception)
                {
                    logger.LogWarning(exception, "Failed to drain ffmpeg output for process {ProcessId}", process.Id);
                }
            }
        }

        Process BuildProcess(IReadOnlyList<string> arguments, string workingDirectory)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = audioConfiguration.Ffmpeg.ExecutableName,
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            // One entry per argument: a file name can never add options to the command line.
            foreach (var argument in arguments)
                startInfo.ArgumentList.Add(argument);

            return new Process { StartInfo = startInfo };
        }

        internal static IReadOnlyList<string> BuildAudioFileArguments(
            string sourceFilePath,
            string outputDirectory,
            FfmpegConfiguration ffmpegConfiguration,
            IReadOnlyList<AudioRendition> renditions) =>
            [
                "-y", "-hide_banner", "-loglevel", "error",
                .. BuildSourceInputArguments(sourceFilePath),
                .. renditions.SelectMany(rendition =>
                    BuildOutputArguments(outputDirectory, ffmpegConfiguration, rendition))
            ];

        static IReadOnlyList<string> BuildOutputArguments(
            string outputDirectory,
            FfmpegConfiguration ffmpegConfiguration,
            AudioRendition rendition) =>
            [
                "-vn",
                "-map", "0:a",
                "-c:a", ffmpegConfiguration.AudioCodec,
                "-b:a", $"{rendition.BitrateKbps}k",
                "-ac", ffmpegConfiguration.AudioChannels.ToString(CultureInfo.InvariantCulture),
                "-ar", ffmpegConfiguration.AudioSampleRate.ToString(CultureInfo.InvariantCulture),
                "-profile:a", ffmpegConfiguration.AudioProfile,
                "-movflags", "+faststart",
                // Separated by spaces. A value that contains a space is not supported.
                .. ffmpegConfiguration.AdditionalArguments.Split(' ', StringSplitOptions.RemoveEmptyEntries),
                Path.Combine(outputDirectory, rendition.FileName)
            ];

        static IReadOnlyList<string> BuildProbeSourceArguments(string filePath) =>
            ["-hide_banner", .. BuildSourceInputArguments(filePath)];

        static IReadOnlyList<string> BuildSourceInputArguments(string filePath) =>
            ["-nostdin", "-protocol_whitelist", "file", "-format_whitelist", SourceFormats, "-i", filePath];

        static IReadOnlyList<string> BuildValidateAudioArguments(string filePath) =>
            ["-v", "error", "-i", filePath, "-map", "0:a:0", "-f", "null", "-"];

        static IReadOnlyList<string> BuildProbeDurationArguments(string filePath) =>
            ["-hide_banner", "-i", filePath, "-f", "null", "-"];
    }
}
