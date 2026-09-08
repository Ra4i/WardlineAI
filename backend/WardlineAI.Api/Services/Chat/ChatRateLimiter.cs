using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Chat;

// Per-user throttling for ChatHub.SendMessage — TASK-032.
//
// ASP.NET Core's rate-limiting middleware governs the HTTP request
// pipeline: the hub's initial connection request, not each SendMessage call
// made afterwards over an already-open SignalR connection. A message-level
// limit needs its own limiter, checked explicitly by the hub before it does
// any work for a call — see ChatHub.SendMessage.
//
// One partition per user, not per connection: the same person reconnecting
// to dodge a limit must not receive a fresh allowance for it.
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

    // True if the caller may send now; false if they must wait. Never
    // throws — the hub reads this like any other check and decides what to
    // hand back to the client, the same as any ordinary "could not advance
    // the conversation" outcome.
    public bool TryAcquire(Guid userId) => _limiter.AttemptAcquire(userId).IsAcquired;

    public void Dispose() => _limiter.Dispose();
}
