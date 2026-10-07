using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Tests;

public class ChatRateLimiterTests
{
    private static ChatRateLimiter CreateLimiter(int permitLimit) =>
        new(Options.Create(new RateLimitingOptions
        {
            ChatPermitLimit = permitLimit,
            ChatWindowSeconds = 60,
        }));

    [Fact]
    public void Acquires_succeed_up_to_the_permit_limit()
    {
        using var limiter = CreateLimiter(permitLimit: 3);
        var userId = Guid.NewGuid();

        Assert.True(limiter.TryAcquire(userId));
        Assert.True(limiter.TryAcquire(userId));
        Assert.True(limiter.TryAcquire(userId));
    }

    [Fact]
    public void An_acquire_past_the_permit_limit_fails()
    {
        using var limiter = CreateLimiter(permitLimit: 2);
        var userId = Guid.NewGuid();

        limiter.TryAcquire(userId);
        limiter.TryAcquire(userId);

        Assert.False(limiter.TryAcquire(userId));
    }

    [Fact]
    public void Different_users_have_independent_allowances()
    {
        using var limiter = CreateLimiter(permitLimit: 1);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        Assert.True(limiter.TryAcquire(first));
        Assert.False(limiter.TryAcquire(first));

        Assert.True(limiter.TryAcquire(second));
    }
}
