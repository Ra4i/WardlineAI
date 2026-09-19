using System.Runtime.CompilerServices;
using WardlineAI.Api.Entities.Profile;

namespace WardlineAI.Api.Services.Chat;

// Selects the companion chat's reply from a curated, hand-authored bank
// instead of generating one with a model — see ai-service/README.md's
// "Dialogue engine" section for the ownership/safety/predictability
// trade-off this is a deliberate choice, not a placeholder for. This
// replaced LlmChatService (now deleted), which called an LLM provider
// directly.
//
// Given TASK-034's emotion tag for the message just received and the
// caller's own persona (their stored mode), this picks one pre-written line
// from ResponseBankRepository, never repeating the same variant twice in a
// row for the same conversation and tag (see ResponseVariantTracker).
//
// This class only selects and chunks text; it enforces nothing about
// crisis-risk itself — see ChatTurnOrchestrator, which applies
// CrisisSafety.EnsureCrisisPointer to whatever this returns, exactly as it
// did to an LLM's own reply before. That split still matters with no LLM in
// the picture: TASK-019's guarantee cannot be allowed to depend on a bank
// entry happening to mention 112 on its own.
public sealed class DialogueEngineService(ResponseBankRepository banks, ResponseVariantTracker tracker)
{
    // Small enough that a chunk still reads as "typed", not dumped — the
    // same visual streaming effect a token-by-token LLM stream gave for
    // free, now simulated over text that is available instantly.
    private const int WordsPerChunk = 3;
    private static readonly TimeSpan ChunkDelay = TimeSpan.FromMilliseconds(40);

    public string SelectReply(UserMode? mode, string emotionTag, Guid conversationId)
    {
        var bank = banks.ForMode(mode);

        // A tag the bank has no entry for cannot happen once
        // ResponseBankRepository has validated every bank covers
        // EmotionTags.All at startup — this is a defensive fallback, not a
        // path any known input reaches.
        var variants = bank.TryGetValue(emotionTag, out var known) ? known : bank[EmotionTags.Neutral];

        var index = tracker.NextIndex(conversationId, emotionTag, variants.Count);

        return variants[index];
    }

    // Splits the selected reply into small word groups and streams them
    // with a short delay between each. Generation itself is instant, but
    // the client still expects the word-by-word arrival an LLM stream used
    // to produce — see ChatTurnOrchestrator, which forwards each chunk as
    // a ChatStreamChunk.Delta.
    public static async IAsyncEnumerable<string> StreamAsync(
        string text, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var words = text.Split(' ');

        for (var i = 0; i < words.Length; i += WordsPerChunk)
        {
            var chunk = string.Join(' ', words.Skip(i).Take(WordsPerChunk));

            // A leading space on every chunk but the first, so joining the
            // yielded pieces back together reproduces the original text
            // exactly rather than losing the space each Split(' ') consumed.
            yield return i == 0 ? chunk : " " + chunk;

            await Task.Delay(ChunkDelay, cancellationToken);
        }
    }
}
