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

        [GeneratedRegex(@"Duration:\s*(\d+):(\d{2}):(\d{2}(?:\.\d+)?)", RegexOptions.IgnoreCase)]
        private static partial Regex DurationRegex();

        public async Task<AudioTranscodeResult> TranscodeToAudioFileAsync(Stream audioStream, string destinationPath, CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(destinationPath);

            logger.LogInformation("Starting audio transcoding for {DestinationPath}", destinationPath);

            var executionResult = await ExecuteFfmpegAsync(
                BuildAudioFileArguments(destinationPath, audioConfiguration.Ffmpeg),
                destinationPath,
                "TranscodeToAudioFile",
                cancellationToken,
                inputStream: audioStream);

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
            string arguments,
            string workingDirectory,
            string operationName,
            CancellationToken cancellationToken,
            Stream? inputStream = null)
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var executionCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            executionCancellation.CancelAfter(audioConfiguration.TranscodingTimeout);
            var executionToken = executionCancellation.Token;

            using var process = BuildProcess(arguments, workingDirectory, redirectStandardInput: inputStream != null);
            process.Start();

            logger.LogDebug("[{Operation}] ffmpeg started (PID: {ProcessId})", operationName, process.Id);

            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();

            try
            {
                if (inputStream != null)
                {
                    if (inputStream.CanSeek)
                        inputStream.Position = 0;

                    try
                    {
                        await inputStream.CopyToAsync(process.StandardInput.BaseStream, executionToken);
                        process.StandardInput.Close();
                    }
                    catch (IOException exception)
                    {
                        // ffmpeg closed its input early, for example because the input is invalid.
                        // The exit code reported below tells the caller what happened.
                        logger.LogWarning(exception, "[{Operation}] ffmpeg closed its input before the stream was fully written", operationName);
                    }
                }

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
                        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
                    }
                    catch (Exception exception)
                    {
                        logger.LogWarning(exception, "Failed to stop ffmpeg process {ProcessId}", process.Id);
                    }
                }

                try
                {
                    await Task.WhenAll(outputTask, errorTask).WaitAsync(TimeSpan.FromSeconds(5));
                }
                catch (Exception exception)
                {
                    logger.LogWarning(exception, "Failed to drain ffmpeg output for process {ProcessId}", process.Id);
                }
            }
        }

        Process BuildProcess(string arguments, string workingDirectory, bool redirectStandardInput)
            => new Process()
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = audioConfiguration.Ffmpeg.ExecutableName,
                    WorkingDirectory = workingDirectory,
                    Arguments = arguments,
                    RedirectStandardInput = redirectStandardInput,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
            };

        static string BuildAudioFileArguments(string outputDirectory, FfmpegConfiguration ffmpegConfiguration)
        {
            var outputPath = Path.Combine(outputDirectory, ffmpegConfiguration.OutputFileName);
            var additionalArguments = string.IsNullOrWhiteSpace(ffmpegConfiguration.AdditionalArguments)
                ? string.Empty
                : $" {ffmpegConfiguration.AdditionalArguments.Trim()}";

            return "-y -hide_banner -loglevel error " +
                   "-i pipe:0 " +
                   "-vn " +
                   "-map 0:a " +
                   $"-c:a {ffmpegConfiguration.AudioCodec} " +
                   $"-b:a {ffmpegConfiguration.AudioBitrate} " +
                   $"-ac {ffmpegConfiguration.AudioChannels} " +
                   $"-ar {ffmpegConfiguration.AudioSampleRate} " +
                   $"-profile:a {ffmpegConfiguration.AudioProfile} " +
                   "-movflags +faststart" +
                   additionalArguments +
                   $" \"{outputPath}\"";
        }

        static string BuildValidateAudioArguments(string filePath)
            => $"-v error -i \"{filePath}\" -map 0:a:0 -f null -";

        static string BuildProbeDurationArguments(string filePath)
            => $"-hide_banner -i \"{filePath}\" -f null -";
    }
}
