using System.Threading.Channels;
using Microsoft.Extensions.Logging.Abstractions;
using Musify.Infrastructure.Jobs;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Infrastructure.Tests.Jobs
{
    public sealed class PeriodicJobTests
    {
        static readonly TimeSpan _interval = TimeSpan.FromMinutes(5);

        [Fact]
        public async Task Job_RunsAtTheStartAndOnEveryInterval_EvenAfterAFailure()
        {
            var clock = TestClock.Create();
            using var job = new FailingOnceJob(clock);
            await job.StartAsync(TestContext.Current.CancellationToken);
            Assert.Equal(1, await job.Runs.ReadAsync(TestContext.Current.CancellationToken));

            clock.Advance(_interval);
            Assert.Equal(2, await job.Runs.ReadAsync(TestContext.Current.CancellationToken));

            await job.StopAsync(TestContext.Current.CancellationToken);
            clock.Advance(_interval);
            Assert.False(job.Runs.TryRead(out _));
        }

        sealed class FailingOnceJob(TimeProvider timeProvider)
            : PeriodicJob(nameof(FailingOnceJob), _interval, NullLogger.Instance, timeProvider)
        {
            readonly Channel<int> _runs = Channel.CreateUnbounded<int>();

            int _count;

            public ChannelReader<int> Runs => _runs.Reader;

            internal override async Task RunAsync(CancellationToken cancellationToken)
            {
                _count++;
                await _runs.Writer.WriteAsync(_count, cancellationToken);

                if (_count == 1)
                    throw new InvalidOperationException("The first run failed.");
            }
        }
    }
}
