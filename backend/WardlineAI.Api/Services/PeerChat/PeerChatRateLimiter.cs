using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.PeerChat;

// Per person, in two halves: no two messages closer than a few seconds, and no
// more than a set number in a minute. Same shape as ChatRateLimiter, and like
// it the limit is on posting only -- reading goes through the general limiter.
public sealed class PeerChatRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<Guid>? _spacing;
    private readonly PartitionedRateLimiter<Guid> _perMinute;

    public PeerChatRateLimiter(IOptions<PeerChatOptions> options)
    {
        var configured = options.Value;

        if (configured.MinSecondsBetweenMessages > 0)
        {
            // One segment makes the window fixed: one permit, then nothing
            // until the window has passed.
            _spacing = PartitionedRateLimiter.Create<Guid, Guid>(userId =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    userId,
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = 1,
                        Window = TimeSpan.FromSeconds(configured.MinSecondsBetweenMessages),
                        SegmentsPerWindow = 1,
                        QueueLimit = 0,
                    }));
        }

        _perMinute = PartitionedRateLimiter.Create<Guid, Guid>(userId =>
            RateLimitPartition.GetSlidingWindowLimiter(
                userId,
                _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = configured.MessagesPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 6,
                    QueueLimit = 0,
                }));
    }

    public bool TryAcquire(Guid userId)
    {
        // The per-minute budget is only spent by a message the spacing allows.
        if (_spacing is not null && !_spacing.AttemptAcquire(userId).IsAcquired)
        {
            return false;
        }

        return _perMinute.AttemptAcquire(userId).IsAcquired;
    }

    public void Dispose()
    {
        _spacing?.Dispose();
        _perMinute.Dispose();
    }
}
