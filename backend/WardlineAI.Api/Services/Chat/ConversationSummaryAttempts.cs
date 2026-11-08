using System.Collections.Concurrent;

namespace WardlineAI.Api.Services.Chat;

// How many summaries of each conversation have failed in a row, so that a
// batch the model cannot summarize is retried a bounded number of times
// (Chat:SummarizeMaxAttempts) rather than on every turn forever. Kept in
// memory: an API restart allows the attempts again.
public sealed class ConversationSummaryAttempts
{
    private readonly ConcurrentDictionary<Guid, int> _failures = new();

    public int FailuresInARow(Guid conversationId) => _failures.GetValueOrDefault(conversationId);

    // The count after this failure.
    public int RecordFailure(Guid conversationId) =>
        _failures.AddOrUpdate(conversationId, 1, (_, failures) => failures + 1);

    public void RecordSuccess(Guid conversationId) => _failures.TryRemove(conversationId, out _);
}
