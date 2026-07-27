using Microsoft.Extensions.Caching.Memory;

namespace MSG.BlazorApp.Infrastructure.Security;

// Single-process, in-memory fixed-window counter. This is deliberately simple (not a
// distributed limiter) -- its job is to blunt credential-stuffing/registration/forgot-password
// abuse from a given client, not to be a precise, multi-instance-consistent rate limiter.
public class MemoryCacheRequestThrottle : IRequestThrottle
{
    private readonly IMemoryCache _cache;

    public MemoryCacheRequestThrottle(IMemoryCache cache) => _cache = cache;

    public bool IsAllowed(string key, int maxAttempts, TimeSpan window)
    {
        var counter = _cache.GetOrCreate(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = window;
            return new Counter();
        })!;

        lock (counter)
        {
            if (counter.Count >= maxAttempts) return false;
            counter.Count++;
            return true;
        }
    }

    private sealed class Counter
    {
        public int Count;
    }
}
