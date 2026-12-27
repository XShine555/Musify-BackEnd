using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Musify.Infrastructure.Jobs
{
    /// <summary>Runs when the host starts and then once per interval. A failed run waits for the next one.</summary>
    public abstract class PeriodicJob(string name, TimeSpan interval, ILogger logger, TimeProvider timeProvider)
        : BackgroundService
    {
        protected string Name { get; } = name;

        protected ILogger Logger { get; } = logger;

        protected TimeProvider TimeProvider { get; } = timeProvider;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            Logger.LogInformation("{Job} started (interval: {Interval}s)", Name, interval.TotalSeconds);

            using var timer = new PeriodicTimer(interval, TimeProvider);

            do
            {
                try
                {
                    await RunAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    Logger.LogError(exception, "{Job} failed", Name);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        internal abstract Task RunAsync(CancellationToken cancellationToken);
    }
}
