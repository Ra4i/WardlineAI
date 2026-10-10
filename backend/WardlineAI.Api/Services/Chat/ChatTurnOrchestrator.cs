using System.Runtime.CompilerServices;
using WardlineAI.Api.Contracts.Chat;

namespace WardlineAI.Api.Services.Chat;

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

        var keywordCrisis = CrisisKeywords.IsCrisis(text);

        // A keyword hit needs nothing from the classifier, so it is not called:
        // a slow or dead ai-service must not delay the crisis pointer. The
        // message is tagged crisis-risk, as the classifier would tag it.
        var emotionTag = keywordCrisis
            ? EmotionTags.CrisisRisk
            : await SafeEmotionTagAsync(aiService.ClassifyEmotionAsync(text, cancellationToken));

        // Keyword check is the backstop: it still fires when ai-service is down
        // and the emotion tag falls back to neutral.
        var crisisDetected = keywordCrisis || emotionTag == EmotionTags.CrisisRisk;

        var selected = dialogueEngine.SelectReply(mode, emotionTag, conversation.Id);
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
