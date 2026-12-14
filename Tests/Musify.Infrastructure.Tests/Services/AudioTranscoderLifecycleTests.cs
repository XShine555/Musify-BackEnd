using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Infrastructure.Configuration;
using Musify.Infrastructure.Services;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    public sealed class AudioTranscoderLifecycleTests
    {
        public static bool SupportsExecutableScripts => !OperatingSystem.IsWindows();

        [Fact(Skip = "This test requires executable Unix scripts.", SkipUnless = nameof(SupportsExecutableScripts))]
        public async Task CancellationDuringExecution_StopsTheProcess()
        {
            await VerifyStoppedProcessAsync(triggerTimeout: false);
        }

        [Fact(Skip = "This test requires executable Unix scripts.", SkipUnless = nameof(SupportsExecutableScripts))]
        public async Task TimeoutDuringExecution_StopsTheProcess()
        {
            await VerifyStoppedProcessAsync(triggerTimeout: true);
        }

        static async Task VerifyStoppedProcessAsync(bool triggerTimeout)
        {
            if (OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException("This test uses an executable shell script.");
            }

            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(directory);

            try
            {
                var executable = Path.Combine(directory, "fake-ffmpeg");
                await File.WriteAllTextAsync(executable, "#!/bin/sh\necho $$ > fake.pid\nsleep 60\n",
                    TestContext.Current.CancellationToken);
                File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

                var configuration = new AudioConfiguration
                {
                    TranscodingTimeout = triggerTimeout ? TimeSpan.FromSeconds(2) : TimeSpan.FromSeconds(10),
                    Ffmpeg = new FfmpegConfiguration { ExecutableName = executable }
                };
                var service = new AudioTranscoderService(NullLogger<AudioTranscoderService>.Instance, configuration);
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
                var sourcePath = Path.Combine(directory, "source.mp3");
                await File.WriteAllBytesAsync(
                    sourcePath,
                    new byte[2 * 1024 * 1024],
                    TestContext.Current.CancellationToken);
                var execution = service.TranscodeToAudioFilesAsync(sourcePath, directory, cancellation.Token);

                var pidPath = Path.Combine(directory, "fake.pid");
                using var startupTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                while (!File.Exists(pidPath))
                {
                    await Task.Delay(25, startupTimeout.Token);
                }

                var processId = int.Parse(await File.ReadAllTextAsync(pidPath, TestContext.Current.CancellationToken), CultureInfo.InvariantCulture);
                using var process = Process.GetProcessById(processId);

                if (triggerTimeout)
                {
                    await Assert.ThrowsAsync<TimeoutException>(() => execution.WaitAsync(TimeSpan.FromSeconds(10)));
                }
                else
                {
                    await cancellation.CancelAsync();
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution.WaitAsync(TimeSpan.FromSeconds(10)));
                }

                Assert.True(process.HasExited);
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
