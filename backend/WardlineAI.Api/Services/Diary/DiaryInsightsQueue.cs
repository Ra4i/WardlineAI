using System.Threading.Channels;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Diary;

public sealed class DiaryInsightsQueue
{
    private readonly Channel<Guid> _channel;
    private readonly ILogger<DiaryInsightsQueue> _logger;

    public DiaryInsightsQueue(
        IOptions<DiaryInsightsOptions> options,
        ILogger<DiaryInsightsQueue> logger)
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

    public bool Enqueue(Guid userId)
    {
        if (_channel.Writer.TryWrite(userId))
        {
            return true;
        }

        _logger.LogWarning(
            "The diary insights queue is full; a refresh for user {UserId} was dropped. "
            + "The nightly sweep will pick it up.",
            userId);

        return false;
    }

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
