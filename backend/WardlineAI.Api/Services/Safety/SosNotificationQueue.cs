using System.Threading.Channels;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Safety;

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
                // Wait, not DropWrite: DropWrite makes TryWrite report success
                // while discarding the item, so a full queue was never noticed.
                // With Wait, TryWrite returns false and Enqueue can say so.
                FullMode = BoundedChannelFullMode.Wait,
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

        _logger.LogError(
            "The SOS notification queue is full; delivery for event {SosEventId} was dropped.",
            sosEventId);

        return false;
    }

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
