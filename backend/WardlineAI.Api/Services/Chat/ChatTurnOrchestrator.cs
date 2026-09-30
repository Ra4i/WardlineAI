using System.Runtime.CompilerServices;
using WardlineAI.Api.Contracts.Chat;

namespace WardlineAI.Api.Services.Chat;

// Runs one turn of the companion chat end to end: classifies the user's
// message with the trained emotion classifier (TASK-034), selects a
// persona-appropriate canned reply from DialogueEngineService, enforces
// TASK-019's crisis-resources rule regardless of what the classifier said or
// whether it could be reached at all, streams the reply back in small
// chunks, and persists both sides of the exchange — all before
// ChatHub.SendMessage's stream to the client ends.
//
// Kept out of ChatHub for the same reason ChatService is: a hub method that
// is also an async iterator is already awkward enough to read without this
// much branching living in it too.
public sealed class ChatTurnOrchestrator(
    ChatService chat,
    DialogueEngineService dialogueEngine,
    AiServiceClient aiService,
    ILogger<ChatTurnOrchestrator> logger)
{
    public async IAsyncEnumerable<ChatStreamChunk> RunTurnAsync(
        Guid userId, string text, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var conversation = await chat.GetOrCreateActiveConversationAsync(userId, cancellationToken);
        var mode = await chat.ResolveModeAsync(userId, cancellationToken);

        // A pure, synchronous check on the message itself (CrisisKeywords),
        // independent of anything the classifier says — the same
        // false-positive-biased backstop TASK-019 always leaned on, kept so
        // the guarantee below still holds when ai-service cannot be reached
        // at all (SafeEmotionTagAsync then answers "neutral").
        var keywordCrisis = CrisisKeywords.IsCrisis(text);

        // Unlike the retired LlmChatService flow, this is on the critical
        // path rather than a side call started alongside a reply already in
        // flight: which reply gets picked depends on this tag, so there is
        // nothing to select until it (or its "neutral" fallback) is known.
        var emotionTag = await SafeEmotionTagAsync(aiService.ClassifyEmotionAsync(text, cancellationToken));

        // TASK-019's hard rule, from here down: whatever the classifier
        // said, or failed to say, a message flagged by either signal is
        // never left with less than a pointer to 112 — never dependent on
        // the selected bank line having mentioned one itself. See
        // CrisisSafety's own header for why appending it in code, rather
        // than trusting bank content, is the version of this rule that
        // cannot be talked out of running.
        var crisisDetected = keywordCrisis || emotionTag == EmotionTags.CrisisRisk;

        var selected = dialogueEngine.SelectReply(mode, emotionTag, conversation.Id);
        // "Recently" rather than "last turn": after a suppressed turn the
        // very next one would otherwise look pointer-free and replay it.
        var pointerShownLastTurn = (await chat.RecentAssistantMessagesAsync(
            conversation.Id, CrisisSafety.PointerCooldownTurns, cancellationToken))
            .Any(CrisisSafety.ContainsPointer);
        var finalReply = CrisisSafety.EnsureCrisisPointer(
            selected, crisisDetected, mode, pointerShownLastTurn, keywordCrisis);

        await foreach (var chunk in DialogueEngineService.StreamAsync(finalReply, cancellationToken))
        {
            yield return ChatStreamChunk.Delta(chunk);
        }

        await chat.AppendMessageAsync(conversation.Id, MessageRoles.User, text, emotionTag, cancellationToken);
        await chat.AppendMessageAsync(conversation.Id, MessageRoles.Assistant, finalReply, null, cancellationToken);

        yield return ChatStreamChunk.Final(crisisDetected);
    }

    // Classification failing, or ai-service being unreachable entirely,
    // must never fail a turn — the dialogue engine has no reply of its own
    // to fall back to, so the neutral bank, reached through the neutral
    // tag, is the honest answer for "no reading was available".
    private async Task<string> SafeEmotionTagAsync(Task<string?> emotionTask)
    {
        try
        {
            return await emotionTask ?? EmotionTags.Neutral;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Emotion classification failed; falling back to the neutral response bank.");
            return EmotionTags.Neutral;
        }
    }
}
