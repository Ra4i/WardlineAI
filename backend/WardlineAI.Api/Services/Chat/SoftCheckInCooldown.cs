using System.Collections.Concurrent;

namespace WardlineAI.Api.Services.Chat;

// When each conversation last had the soft crisis check-in added, so it is
// asked at most once every Chat:SoftCheckInCooldownTurns turns rather than on
// nearly every turn — on the held-out sets most ordinary messages fall in the
// soft tier, so without this the gentle question would never stop.
//
// Only the soft tier is rate-limited. A full-tier message or a CrisisKeywords
// hit never consults this: the 112 pointer has its own, separate cooldown
// (CrisisSafety.PointerCooldownTurns).
//
// Kept in memory, like ConversationSummaryAttempts: an API restart allows one
// check-in sooner than it would have been, which is the harmless direction —
// a missed crisis response is never the cost here, only one extra question.
public sealed class SoftCheckInCooldown
{
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _lastAskedAt = new();

    // The user message that last got the check-in, or null if this
    // conversation has not had one since the API started.
    public DateTimeOffset? LastAskedAt(Guid conversationId) =>
        _lastAskedAt.TryGetValue(conversationId, out var at) ? at : null;

    public void Record(Guid conversationId, DateTimeOffset askedAt) =>
        _lastAskedAt[conversationId] = askedAt;
}
