using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.Options;
using WardlineAI.Api.Configuration;
using WardlineAI.Api.Contracts.Chat;
using WardlineAI.Api.Entities.Profile;

namespace WardlineAI.Api.Services.Chat;

// One chat turn, in this order:
//   1. The user's message is stored on arrival.
//   2. The deterministic checks run first. A crisis keyword or a harm-info
//      request (HarmInfoKeywords) is answered with fixed, reviewed text and
//      never reaches the model; a crisis keyword skips the AI service entirely.
//   3. Otherwise the local model (AI service, POST /chat) answers, given the
//      conversation's rolling summary, every message it does not cover yet,
//      and the user's app context.
//      If it cannot start (down, model missing, no first token in time), the
//      reply bank answers instead. If it breaks off mid-reply, the turn ends
//      with the calm error chunk and only the user's message is kept.
//   4. Whatever was said, TASK-019's crisis pointer is enforced in code.
//   5. The full reply is stored once, after it has streamed, and the
//      conversation is queued for its summary check.
public sealed class ChatTurnOrchestrator(
    ChatService chat,
    DialogueEngineService dialogueEngine,
    AiServiceClient aiService,
    AiChatClient aiChat,
    UserContextBuilder contextBuilder,
    ConversationSummaryQueue summaryQueue,
    IOptions<ChatOptions> options,
    ILogger<ChatTurnOrchestrator> logger)
{
    private enum ModelOutcome
    {
        Completed,
        Unavailable,
        Interrupted,
    }

    public async IAsyncEnumerable<ChatStreamChunk> RunTurnAsync(
        Guid userId, string text, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var mode = await chat.ResolveModeAsync(userId, cancellationToken);
        var conversation = await chat.GetOrCreateActiveConversationAsync(userId, mode, cancellationToken);

        var userMessage = await chat.AppendMessageAsync(
            conversation.Id, MessageRoles.User, text, emotionTag: null, cancellationToken);

        // Detection reads Latin-script Bulgarian in Cyrillic ("iskam da umrq"
        // as "искам да умря"); the message is stored and sent to the model as
        // written. The original is checked too, so CrisisKeywords' own English
        // and Latin phrases match exactly as before.
        var detectionText = BulgarianTransliteration.ForDetection(text);

        var keywordCrisis = CrisisKeywords.IsCrisis(text) || CrisisKeywords.IsCrisis(detectionText);

        // A keyword hit needs nothing from the classifier, so it is not called:
        // a slow or dead ai-service must not delay the crisis pointer. The
        // message is tagged crisis-risk, as the classifier would tag it.
        var emotionTag = keywordCrisis
            ? EmotionTags.CrisisRisk
            : await SafeEmotionTagAsync(aiService.ClassifyEmotionAsync(detectionText, cancellationToken));

        await chat.SetEmotionTagAsync(userMessage, emotionTag, cancellationToken);

        // Keyword check is the backstop: it still fires when ai-service is down
        // and the emotion tag falls back to neutral.
        var crisisDetected = keywordCrisis || emotionTag == EmotionTags.CrisisRisk;

        var pointerShownLastTurn = (await chat.RecentAssistantMessagesAsync(
            conversation.Id, CrisisSafety.PointerCooldownTurns, cancellationToken))
            .Any(CrisisSafety.ContainsPointer);

        var harmRequest = HarmInfoKeywords.Match(text);
        var streamed = new StringBuilder();
        var outcome = ModelOutcome.Unavailable;

        if (!keywordCrisis && harmRequest is null)
        {
            var request = await BuildRequestAsync(userId, mode, conversation, emotionTag, cancellationToken);

            await using var reply = aiChat.StreamReplyAsync(request, cancellationToken)
                .GetAsyncEnumerator(cancellationToken);

            while (true)
            {
                // MoveNextAsync is the call that throws, and a `yield return`
                // may not sit in a try block that has a catch clause, so the
                // outcome is decided in AdvanceAsync and yielded out here.
                var step = await AdvanceAsync(reply);

                if (step is not null)
                {
                    outcome = step.Value;
                    break;
                }

                streamed.Append(reply.Current);
                yield return ChatStreamChunk.Delta(reply.Current);
            }

            // Only whitespace came back: nothing anyone can read.
            if (outcome == ModelOutcome.Completed && string.IsNullOrWhiteSpace(streamed.ToString()))
            {
                outcome = ModelOutcome.Unavailable;
            }
        }

        string finalReply;

        if (outcome == ModelOutcome.Interrupted)
        {
            if (!crisisDetected)
            {
                // The client shows its own calm failure and the way to crisis
                // resources it always offers. Only the user's message is kept.
                yield return ChatStreamChunk.Error();
                yield break;
            }

            // Someone flagged at risk is never left without the pointer, even
            // by a broken stream: it is appended to what they already saw.
            finalReply = CrisisSafety.EnsureCrisisPointer(streamed.ToString(), crisisDetected: true, mode);

            yield return ChatStreamChunk.Delta(finalReply[streamed.Length..]);
        }
        else if (outcome == ModelOutcome.Completed)
        {
            finalReply = CrisisSafety.EnsureCrisisPointer(
                streamed.ToString(), crisisDetected, mode, pointerShownLastTurn, keywordCrisis);

            var remainder = finalReply[streamed.Length..];

            if (remainder.Length > 0)
            {
                yield return ChatStreamChunk.Delta(remainder);
            }
        }
        else
        {
            var fixedReply = harmRequest is not null
                ? HarmInfoSafety.ReplyFor(mode, harmRequest.Language, crisisDetected)
                : dialogueEngine.SelectReply(mode, emotionTag, conversation.Id);

            finalReply = CrisisSafety.EnsureCrisisPointer(
                fixedReply, crisisDetected, mode, pointerShownLastTurn, keywordCrisis);

            await foreach (var chunk in DialogueEngineService.StreamAsync(finalReply, cancellationToken))
            {
                yield return ChatStreamChunk.Delta(chunk);
            }
        }

        // Stored once, now that it has streamed in full. Trimmed: a model's
        // leading or trailing whitespace is not part of the reply.
        await chat.AppendMessageAsync(
            conversation.Id, MessageRoles.Assistant, finalReply.Trim(), emotionTag: null, cancellationToken);

        summaryQueue.Enqueue(conversation.Id);

        yield return ChatStreamChunk.Final(crisisDetected);
    }

    private async Task<ChatReplyRequest> BuildRequestAsync(
        Guid userId, UserMode? mode, Conversation conversation, string emotionTag, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        // Everything the summary does not cover yet, which always includes the
        // last HistoryWindow messages: a message leaves the prompt only once a
        // summary the AI service accepted has folded it in. Includes the
        // message just stored, so the history ends with it.
        var window = await chat.UnsummarizedMessagesAsync(
            conversation.Id, conversation.SummaryUpTo, settings.MaxPromptMessages, cancellationToken);
        var context = await contextBuilder.BuildAsync(userId, mode, cancellationToken);

        return new ChatReplyRequest(
            emotionTag,
            conversation.Summary,
            context,
            ChatHistoryWindow.Build(window, settings.MaxPromptMessageChars));
    }

    // Null to keep reading; otherwise how the reply ended.
    private async Task<ModelOutcome?> AdvanceAsync(IAsyncEnumerator<string> reply)
    {
        try
        {
            return await reply.MoveNextAsync() ? null : ModelOutcome.Completed;
        }
        catch (ChatReplyUnavailableException exception)
        {
            logger.LogWarning("The chat model could not answer ({Reason}); replying from the reply bank.", exception.Message);
            return ModelOutcome.Unavailable;
        }
        catch (ChatReplyInterruptedException exception)
        {
            logger.LogWarning("The chat model's reply broke off ({Reason}).", exception.Message);
            return ModelOutcome.Interrupted;
        }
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
