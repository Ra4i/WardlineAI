using System.Threading.Channels;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Chat;

public sealed class ConversationSummaryQueue
{
    private readonly Channel<Guid> _channel;
    private readonly ILogger<ConversationSummaryQueue> _logger;

    public ConversationSummaryQueue(
        IOptions<ChatOptions> options,
        ILogger<ConversationSummaryQueue> logger)
    {
        _logger = logger;

        _channel = Channel.CreateBounded<Guid>(
            new BoundedChannelOptions(options.Value.SummaryQueueCapacity)
            {
                FullMode = BoundedChannelFullMode.DropWrite,

                SingleReader = true,
                SingleWriter = false,
            });
    }

    public bool Enqueue(Guid conversationId)
    {
        if (_channel.Writer.TryWrite(conversationId))
        {
            return true;
        }

        _logger.LogWarning(
            "The conversation summary queue is full; a check for conversation {ConversationId} was dropped. "
            + "Its next turn will queue it again.",
            conversationId);

        return false;
    }

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
