using System.Threading.Channels;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;

namespace WardlineAI.Api.Services.Diary;

// The seam that keeps diary analysis off the diary-save path.
//
// Writing an entry must never wait on a fortnight of analysis and an HTTP call
// to another service — that is a hard requirement of this feature, and the
// reason it is a queue rather than an await. The controller drops a user id in
// here and returns; DiaryInsightsWorker picks it up afterwards and does the
// work in its own scope.
//
// Bounded, and it drops rather than blocks. A full queue means analysis is
// already behind, and the right answer to that is a slightly stale reading for
// one person, not a diary entry that takes longer to save. Nothing is lost
// permanently either way: the nightly sweep finds anyone the queue dropped.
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
                // The one setting that matters: a writer never waits. Everything
                // else about this class follows from it.
                FullMode = BoundedChannelFullMode.DropWrite,

                // One worker reads; several requests write.
                SingleReader = true,
                SingleWriter = false,
            });
    }

    // Asks for this user's insights to be recomputed, soon.
    //
    // Returns false when the request was dropped, which is logged and otherwise
    // ignored: the caller is a diary save, and a save has nothing useful to do
    // about a background feature being busy. Deliberately not async and
    // deliberately not awaited by callers — the whole point is that it cannot
    // make anything wait.
    public bool Enqueue(Guid userId)
    {
        if (_channel.Writer.TryWrite(userId))
        {
            return true;
        }

        // Worth a warning rather than silence: it means analysis is running
        // behind badly enough to fill the queue, which is a fact about the
        // deployment rather than about this user.
        _logger.LogWarning(
            "The diary insights queue is full; a refresh for user {UserId} was dropped. "
            + "The nightly sweep will pick it up.",
            userId);

        return false;
    }

    // The users waiting to be analysed, as they arrive. Read by the worker only.
    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
