using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Musify.Infrastructure.Jobs;
using Musify.Infrastructure.Persistence;
using Musify.Infrastructure.Tests.TestSupport;
using Musify.Tests.Shared;
using Xunit;

namespace Musify.Infrastructure.Tests.Jobs
{
    /// <summary>The clock starts at 12:00 UTC and the job runs at 18:00 UTC.</summary>
    [Collection(InfrastructureCollection.Name)]
    public sealed class DailyJobRunnerTests : IDisposable
    {
        readonly string _jobName = $"test-{Guid.NewGuid():N}";

        readonly FakeTimeProvider _clock = TestClock.Create();

        readonly StubJob _job = new StubJob();

        readonly ServiceProvider _services;

        public DailyJobRunnerTests(InfrastructureTestFixture fixture)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection([new("Database:ConnectionString", fixture.ConnectionString)])
                .Build();
            _services = new ServiceCollection()
                .AddDatabase(configuration)
                .AddScoped(_ => _job)
                .BuildServiceProvider();
        }

        CancellationToken Token => TestContext.Current.CancellationToken;

        public void Dispose() => _services.Dispose();

        // Each runner stands for one start of a worker.
        DailyJobRunner<StubJob> StartWorker() => new DailyJobRunner<StubJob>(
            _jobName,
            new TimeOnly(hour: 18, minute: 0),
            _services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<StubJob>.Instance,
            _clock);

        [Fact]
        public async Task RunAsync_RunsOncePerDayAtItsTime()
        {
            var worker = StartWorker();
            await worker.RunAsync(Token);
            Assert.Equal(1, _job.Runs);

            _clock.Advance(new TimeSpan(hours: 5, minutes: 59, seconds: 0));
            await worker.RunAsync(Token);
            Assert.Equal(1, _job.Runs);

            _clock.Advance(TimeSpan.FromMinutes(1));
            await worker.RunAsync(Token);
            await worker.RunAsync(Token);
            Assert.Equal(2, _job.Runs);

            _clock.Advance(TimeSpan.FromDays(1));
            await worker.RunAsync(Token);
            Assert.Equal(3, _job.Runs);
        }

        [Fact]
        public async Task RunAsync_WorkerStartsAgain_RunsOnlyWhatItMissedAndOnlyOnce()
        {
            await StartWorker().RunAsync(Token);

            _clock.Advance(TimeSpan.FromHours(1));
            await StartWorker().RunAsync(Token);
            Assert.Equal(1, _job.Runs);

            _clock.Advance(TimeSpan.FromDays(3));
            await StartWorker().RunAsync(Token);
            await StartWorker().RunAsync(Token);
            Assert.Equal(2, _job.Runs);
        }

        [Fact]
        public async Task RunAsync_AnotherWorkerIsRunningTheJob_LeavesItToThatOne()
        {
            var firstWorker = StartWorker();
            var secondWorker = StartWorker();
            _job.WhileRunning = async () =>
            {
                _job.WhileRunning = () => Task.CompletedTask;
                await secondWorker.RunAsync(Token);
            };

            await firstWorker.RunAsync(Token);
            _clock.Advance(TimeSpan.FromHours(1));
            await secondWorker.RunAsync(Token);

            Assert.Equal(1, _job.Runs);
        }

        [Fact]
        public async Task RunAsync_JobFails_IsTriedAgainAfterAWhile()
        {
            var worker = StartWorker();
            _job.WhileRunning = () => throw new InvalidOperationException("The job failed.");
            await Assert.ThrowsAsync<InvalidOperationException>(() => worker.RunAsync(Token));

            _job.WhileRunning = () => Task.CompletedTask;
            _clock.Advance(TimeSpan.FromMinutes(1));
            await worker.RunAsync(Token);
            Assert.Equal(1, _job.Runs);

            _clock.Advance(TimeSpan.FromMinutes(14));
            await worker.RunAsync(Token);
            Assert.Equal(2, _job.Runs);

            _clock.Advance(TimeSpan.FromHours(1));
            await worker.RunAsync(Token);
            Assert.Equal(2, _job.Runs);
        }

        sealed class StubJob : IDailyJob
        {
            public int Runs { get; private set; }

            public Func<Task> WhileRunning { get; set; } = () => Task.CompletedTask;

            public Task RunAsync(CancellationToken cancellationToken)
            {
                Runs++;

                return WhileRunning();
            }
        }
    }
}
