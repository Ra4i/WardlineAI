using System.Collections.Concurrent;

namespace WardlineAI.Api.Services.Chat;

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

    private static int SkipPrevious(int candidate, int previous) => candidate >= previous ? candidate + 1 : candidate;
}
