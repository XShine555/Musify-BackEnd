using Microsoft.Extensions.Caching.Memory;
using Musify.Application.Shared.Results;
using Musify.Infrastructure.Services;
using Xunit;

namespace Musify.Infrastructure.Tests.Services
{
    public union CounterResult(int, Failure) : IAppResult<int>;

    public sealed class SingleFlightCacheTests
    {
        static SingleFlightCache CreateCache() => new SingleFlightCache(new MemoryCache(new MemoryCacheOptions()));

        [Fact]
        public async Task GetOrCreateAsync_SecondCallWithinDuration_ReturnsCachedValueWithoutCallingFactory()
        {
            var cache = CreateCache();
            var calls = 0;
            Task<CounterResult> FactoryAsync()
            {
                calls++;
                return Task.FromResult<CounterResult>(calls);
            }

            var first = await cache.GetOrCreateAsync("key", TimeSpan.FromMinutes(1), FactoryAsync);
            var second = await cache.GetOrCreateAsync("key", TimeSpan.FromMinutes(1), FactoryAsync);

            Assert.Equal(1, Assert.IsType<int>(first.Value));
            Assert.Equal(1, Assert.IsType<int>(second.Value));
            Assert.Equal(1, calls);
        }

        [Fact]
        public async Task GetOrCreateAsync_ConcurrentCallsForTheSameKey_CollapseIntoASingleFactoryCall()
        {
            var cache = CreateCache();
            var calls = 0;
            var gate = new SemaphoreSlim(0, 1);

            async Task<CounterResult> FactoryAsync()
            {
                Interlocked.Increment(ref calls);
                await gate.WaitAsync(TestContext.Current.CancellationToken);
                return 7;
            }

            var first = cache.GetOrCreateAsync("concurrent-key", TimeSpan.FromMinutes(1), FactoryAsync);
            var second = cache.GetOrCreateAsync("concurrent-key", TimeSpan.FromMinutes(1), FactoryAsync);
            gate.Release();

            var results = await Task.WhenAll(first, second);

            Assert.Equal(1, calls);
            Assert.All(results, result => Assert.Equal(7, Assert.IsType<int>(result.Value)));
        }

        [Fact]
        public async Task GetOrCreateAsync_FactoryReturnsError_DoesNotCacheIt()
        {
            var cache = CreateCache();
            var calls = 0;
            Task<CounterResult> FactoryAsync()
            {
                calls++;
                return Task.FromResult<CounterResult>(new Failure("boom"));
            }

            await cache.GetOrCreateAsync("error-key", TimeSpan.FromMinutes(1), FactoryAsync);
            await cache.GetOrCreateAsync("error-key", TimeSpan.FromMinutes(1), FactoryAsync);

            Assert.Equal(2, calls);
        }

        [Fact]
        public async Task GetOrCreateAsync_NonPositiveDuration_AlwaysCallsTheFactory()
        {
            var cache = CreateCache();
            var calls = 0;
            Task<CounterResult> FactoryAsync()
            {
                calls++;
                return Task.FromResult<CounterResult>(calls);
            }

            await cache.GetOrCreateAsync("no-cache-key", TimeSpan.Zero, FactoryAsync);
            await cache.GetOrCreateAsync("no-cache-key", TimeSpan.Zero, FactoryAsync);

            Assert.Equal(2, calls);
        }
    }
}
