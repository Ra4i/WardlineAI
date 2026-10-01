using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Chat;

public sealed class ChatRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<Guid> _limiter;

    public ChatRateLimiter(IOptions<RateLimitingOptions> options)
    {
        var configured = options.Value;

        _limiter = PartitionedRateLimiter.Create<Guid, Guid>(userId =>
            RateLimitPartition.GetSlidingWindowLimiter(
                userId,
                _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = configured.ChatPermitLimit,
                    Window = TimeSpan.FromSeconds(configured.ChatWindowSeconds),
                    SegmentsPerWindow = 4,
                    QueueLimit = 0,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                }));
    }

    public bool TryAcquire(Guid userId) => _limiter.AttemptAcquire(userId).IsAcquired;

    public void Dispose() => _limiter.Dispose();
}
