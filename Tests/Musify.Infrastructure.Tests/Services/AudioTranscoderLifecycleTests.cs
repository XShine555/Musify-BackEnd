using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Services;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    public sealed class AudioTranscoderLifecycleTests : IDisposable
    {
        readonly string _directory = Directory.CreateTempSubdirectory("musify-transcoder-").FullName;

        public void Dispose() => Directory.Delete(_directory, recursive: true);

        // Stands in for ffmpeg: ignores its arguments and never ends by itself.
        async Task<string> CreateEndlessExecutableAsync()
        {
            if (OperatingSystem.IsWindows())
            {
                var script = Path.Combine(_directory, "fake-ffmpeg.cmd");
                await File.WriteAllTextAsync(script, "@echo off\r\n:loop\r\ngoto loop\r\n", TestContext.Current.CancellationToken);
                return script;
            }

            var executable = Path.Combine(_directory, "fake-ffmpeg");
            await File.WriteAllTextAsync(executable, "#!/bin/sh\nexec sleep 60\n", TestContext.Current.CancellationToken);
            File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            return executable;
        }

        async Task<AudioTranscoderService> CreateServiceAsync(ProcessStartLogger logger, TimeSpan timeout) =>
            new AudioTranscoderService(logger, new AudioConfiguration
            {
                TranscodingTimeout = timeout,
                Ffmpeg = new FfmpegConfiguration { ExecutableName = await CreateEndlessExecutableAsync() }
            });

        Task TranscodeAsync(AudioTranscoderService service, CancellationToken cancellationToken) =>
            service.TranscodeToAudioFilesAsync(Path.Combine(_directory, "source.mp3"), _directory, cancellationToken);

        [Fact]
        public async Task CancellationDuringExecution_StopsTheProcess()
        {
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            using var logger = new ProcessStartLogger(onStarted: cancellation.Cancel);
            var service = await CreateServiceAsync(logger, timeout: TimeSpan.FromMinutes(1));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => TranscodeAsync(service, cancellation.Token));

            Assert.True(logger.StartedProcess?.HasExited);
        }

        [Fact]
        public async Task TimeoutDuringExecution_StopsTheProcess()
        {
            using var logger = new ProcessStartLogger(onStarted: () => { });
            var service = await CreateServiceAsync(logger, timeout: TimeSpan.FromMilliseconds(200));

            await Assert.ThrowsAsync<TimeoutException>(() => TranscodeAsync(service, TestContext.Current.CancellationToken));

            Assert.True(logger.StartedProcess?.HasExited);
        }

        // The service logs the id of every process it starts, which is the only way to find it from outside.
        sealed class ProcessStartLogger(Action onStarted) : ILogger<AudioTranscoderService>, IDisposable
        {
            public Process? StartedProcess { get; private set; }

            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (StartedProcess != null || state is not IReadOnlyList<KeyValuePair<string, object?>> values)
                    return;

                var processId = values.FirstOrDefault(value => value.Key == "ProcessId").Value;
                if (processId is not int id)
                    return;

                StartedProcess = Process.GetProcessById(id);
                onStarted();
            }

            public void Dispose() => StartedProcess?.Dispose();
        }
    }
}
