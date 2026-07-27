using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using MSG.BlazorApp.Infrastructure.Security;

namespace MSG.BlazorApp.Tests.Security;

public class MemoryCacheRequestThrottleTests
{
    private readonly MemoryCacheRequestThrottle _sut = new(new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public void IsAllowed_UnderLimit_ReturnsTrue()
    {
        for (var i = 0; i < 3; i++)
            _sut.IsAllowed("key-a", maxAttempts: 5, TimeSpan.FromMinutes(1)).Should().BeTrue();
    }

    [Fact]
    public void IsAllowed_AtLimit_ReturnsFalse()
    {
        for (var i = 0; i < 5; i++)
            _sut.IsAllowed("key-b", maxAttempts: 5, TimeSpan.FromMinutes(1)).Should().BeTrue();

        _sut.IsAllowed("key-b", maxAttempts: 5, TimeSpan.FromMinutes(1)).Should().BeFalse();
    }

    [Fact]
    public void IsAllowed_DifferentKeys_AreIndependent()
    {
        for (var i = 0; i < 5; i++)
            _sut.IsAllowed("key-c", maxAttempts: 5, TimeSpan.FromMinutes(1));

        _sut.IsAllowed("key-d", maxAttempts: 5, TimeSpan.FromMinutes(1)).Should().BeTrue();
    }
}
