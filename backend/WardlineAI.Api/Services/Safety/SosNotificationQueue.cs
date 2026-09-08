using System.Threading.Channels;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Safety;

// The seam that keeps notification delivery off the SOS request path — the
// same shape as DiaryInsightsQueue, and for the same non-negotiable reason:
// TASK-024's rule is that crisis-resources display (and the SOS request
// itself) must never wait on a network call to a third-party provider, let
// alone bounded retries with backoff. SosEventsController drops the new
// event's id in here and returns; SosNotificationWorker does the sending
// afterwards, in its own scope.
public sealed class SosNotificationQueue
{
    private readonly Channel<Guid> _channel;
    private readonly ILogger<SosNotificationQueue> _logger;

    public SosNotificationQueue(IOptions<SosNotificationOptions> options, ILogger<SosNotificationQueue> logger)
    {
        _logger = logger;

        _channel = Channel.CreateBounded<Guid>(
            new BoundedChannelOptions(options.Value.QueueCapacity)
            {
                FullMode = BoundedChannelFullMode.DropWrite,
                SingleReader = true,
                SingleWriter = false,
            });
    }

    public bool Enqueue(Guid sosEventId)
    {
        if (_channel.Writer.TryWrite(sosEventId))
        {
            return true;
        }

        // A dropped SOS notification leaves the event row at Pending forever
        // rather than silently disappearing — worth an error, not a warning,
        // given what this queue is for.
        _logger.LogError(
            "The SOS notification queue is full; delivery for event {SosEventId} was dropped.",
            sosEventId);

        return false;
    }

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
