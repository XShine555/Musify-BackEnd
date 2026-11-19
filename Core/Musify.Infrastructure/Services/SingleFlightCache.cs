using System.Collections.Concurrent;
using ErrorOr;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.VisualStudio.Threading;

namespace Musify.Infrastructure.Services
{
    public sealed class SingleFlightCache(IMemoryCache cache)
    {
        readonly ConcurrentDictionary<string, object> _inFlight = new ConcurrentDictionary<string, object>();

        public async Task<ErrorOr<TValue>> GetOrCreateAsync<TValue>(
            string key,
            TimeSpan duration,
            Func<Task<ErrorOr<TValue>>> factory)
        {
            if (duration <= TimeSpan.Zero)
                return await factory();

            if (cache.TryGetValue(key, out TValue? cached) && cached != null)
                return cached;

            var pending = (AsyncLazy<ErrorOr<TValue>>)_inFlight.GetOrAdd(
                key,
                _ => new AsyncLazy<ErrorOr<TValue>>(() => factory(), joinableTaskFactory: null));

            try
            {
                var result = await pending.GetValueAsync();

                if (!result.IsError)
                    cache.Set(key, result.Value, duration);

                return result;
            }
            finally
            {
                _inFlight.TryRemove(key, out _);
            }
        }
    }
}
