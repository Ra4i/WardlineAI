using System.Collections.Concurrent;

namespace WardlineAI.Api.Services.Chat;

// Keeps the dialogue engine (see DialogueEngineService) from repeating the
// exact same canned line twice in a row for the same conversation and
// emotion tag — the one bit of state a bank of static text needs that an
// LLM's own inherent variation used to give for free.
//
// In-memory and keyed by (conversationId, emotionTag), not persisted: a
// process restart forgetting "what was said last" costs nothing worse than
// a coin-flip chance of one repeated line on the first turn after restart,
// which is a fine trade against a DB column and a migration for this alone.
// Registered as a singleton so the state survives the per-hub-method DI
// scope SignalR creates for every call to ChatHub.SendMessage.
public sealed class ResponseVariantTracker
{
    private readonly ConcurrentDictionary<(Guid ConversationId, string EmotionTag), int> _lastIndex = new();

    public int NextIndex(Guid conversationId, string emotionTag, int variantCount)
    {
        if (variantCount <= 1)
        {
            return 0;
        }

        var key = (conversationId, emotionTag);

        var next = _lastIndex.TryGetValue(key, out var previous)
            ? SkipPrevious(Random.Shared.Next(variantCount - 1), previous)
            : Random.Shared.Next(variantCount);

        _lastIndex[key] = next;

        return next;
    }

    // Drawing from [0, variantCount - 1) and shifting every candidate at or
    // past `previous` up by one turns that one excluded slot back into
    // `previous` itself — the result ranges over every index except
    // `previous`, with no rejection sampling needed.
    private static int SkipPrevious(int candidate, int previous) => candidate >= previous ? candidate + 1 : candidate;
}
