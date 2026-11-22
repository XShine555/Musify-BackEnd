using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.VisualStudio.Threading;
using Musify.Application.Shared.Results;

namespace Musify.Infrastructure.Services
{
    public sealed class SingleFlightCache(IMemoryCache cache)
    {
        readonly ConcurrentDictionary<string, object> _inFlight = new ConcurrentDictionary<string, object>();

        // TResult is a use case union. Only successful results are cached; errors are returned to every waiter and never stored.
        public async Task<TResult> GetOrCreateAsync<TResult>(
            string key,
            TimeSpan duration,
            Func<Task<TResult>> factory)
            where TResult : IUnion
        {
            if (duration <= TimeSpan.Zero)
                return await factory();

            if (cache.TryGetValue(key, out TResult? cached) && cached != null)
                return cached;

            var pending = (AsyncLazy<TResult>)_inFlight.GetOrAdd(
                key,
                _ => new AsyncLazy<TResult>(() => factory(), joinableTaskFactory: null));

            try
            {
                var result = await pending.GetValueAsync();

                if (result.Value is not IAppError)
                    cache.Set(key, result, duration);

                return result;
            }
            finally
            {
                _inFlight.TryRemove(key, out _);
            }
        }
    }
}
