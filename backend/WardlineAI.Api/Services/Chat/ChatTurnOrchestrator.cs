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
    SoftCheckInCooldown softCheckIns,
    ResponseVariantTracker variants,
    IOptions<ChatOptions> options,
    ILogger<ChatTurnOrchestrator> logger)
{
    // Its own key in ResponseVariantTracker, so rotating the check-in never
    // disturbs the reply bank's rotation for an emotion tag.
    private const string SoftCheckInVariantKey = "soft-check-in";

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

        // The escalation case belongs here, not with the check-in bucket: a
        // pill count stated as wanting to sleep forever is a crisis, and is
        // treated exactly like a keyword hit — no classifier, no model call.
        var keywordCrisis = CrisisKeywords.IsCrisis(text)
            || CrisisKeywords.IsCrisis(detectionText)
            || CheckInNowKeywords.IsCrisisEscalation(text)
            || CheckInNowKeywords.IsCrisisEscalation(detectionText);

        // A keyword hit needs nothing from the classifier, so it is not called:
        // a slow or dead ai-service must not delay the crisis pointer. It is
        // treated as the full tier, and tagged crisis-risk as the classifier would.
        var classification = keywordCrisis
            ? new EmotionClassification(EmotionTags.CrisisRisk, CrisisTiers.Full)
            : await SafeClassifyAsync(aiService.ClassifyEmotionAsync(detectionText, cancellationToken));

        var emotionTag = classification.Tag;

        await chat.SetEmotionTagAsync(userMessage, emotionTag, cancellationToken);

        // Full crisis mode: the 112 pointer and the crisis override. Only a
        // keyword hit or the classifier's full tier gets here. The keyword
        // check is the backstop — it still fires when ai-service is down and
        // the classification falls back to neutral with no tier.
        // A crisis-risk tag counts too, not only the tier: decide_emotion only
        // ever pairs that tag with the full tier, so this is belt and braces
        // against an ai-service that sends the tag without the field.
        var crisisDetected = keywordCrisis
            || CrisisTiers.IsFull(classification.CrisisTier)
            || emotionTag == EmotionTags.CrisisRisk;

        // The soft tier: enough to check in, not enough to assert a crisis. It
        // adds one line after the history and changes nothing else — no
        // pointer, no override, and the message keeps its ordinary tag.
        //
        // Rate-limited, because most ordinary messages land in this tier: the
        // gentle question is asked at most once every SoftCheckInCooldownTurns
        // turns. Nothing here can suppress a crisis — crisisDetected is
        // already decided above and is checked first.
        var softCrisis = !crisisDetected
            && CrisisTiers.IsSoft(classification.CrisisTier)
            && await SoftCheckInDueAsync(conversation.Id, cancellationToken);

        // A dual-use phrase — a razor, rope, a count of pills — is worth the
        // check-in now rather than on some later turn, so it ignores the
        // cooldown and always uses the variant naming the crisis-resources
        // button. It is never a crisis: a 112 pointer on "Купих си нов
        // бръснач." would be its own harm.
        var checkInNow = !crisisDetected
            && (CheckInNowKeywords.IsMatch(text) || CheckInNowKeywords.IsMatch(detectionText));

        // Fixed, reviewed text appended to whatever the reply turns out to be,
        // the same way CrisisSafety appends its pointer. The model is not asked
        // for it: BgGPT 4B ignored the instruction in both placements tried.
        string? softCheckInLine = null;

        if (checkInNow || softCrisis)
        {
            var language = SoftCheckIn.LanguageOf(detectionText);

            // Recorded either way, so an immediate check-in also starts the
            // cooldown and the next soft turn does not ask again at once.
            softCheckIns.Record(conversation.Id, userMessage.CreatedAt);

            softCheckInLine = checkInNow
                ? SoftCheckIn.LineFor(language, SoftCheckIn.ResourcesVariant)
                : SoftCheckIn.LineFor(
                    language,
                    variants.NextIndex(
                        conversation.Id, SoftCheckInVariantKey, SoftCheckIn.BulgarianLines.Count));

            // The conversation's id and which bucket asked for it; no message
            // content is logged anywhere in this service.
            logger.LogInformation(
                "Added the soft crisis check-in to conversation {ConversationId} ({Reason}).",
                conversation.Id,
                checkInNow ? "dual-use phrase" : "soft tier");
        }

        // Reads the stored flag rather than the replies themselves, so the
        // pointer's cooldown holds even for a message that cannot be decrypted.
        var pointerShownLastTurn = await chat.CrisisPointerShownRecentlyAsync(
            conversation.Id, CrisisSafety.PointerCooldownTurns, cancellationToken);

        var harmRequest = HarmInfoKeywords.Match(text);
        var streamed = new StringBuilder();
        var outcome = ModelOutcome.Unavailable;

        if (!keywordCrisis && harmRequest is null)
        {
            var request = await BuildRequestAsync(
                userId, mode, conversation, emotionTag, cancellationToken);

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
            finalReply = SoftCheckIn.Append(
                CrisisSafety.EnsureCrisisPointer(
                    streamed.ToString(), crisisDetected, mode, pointerShownLastTurn, keywordCrisis),
                softCheckInLine);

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

            finalReply = SoftCheckIn.Append(
                CrisisSafety.EnsureCrisisPointer(
                    fixedReply, crisisDetected, mode, pointerShownLastTurn, keywordCrisis),
                softCheckInLine);

            await foreach (var chunk in DialogueEngineService.StreamAsync(finalReply, cancellationToken))
            {
                yield return ChatStreamChunk.Delta(chunk);
            }
        }

        // Stored once, now that it has streamed in full. Trimmed: a model's
        // leading or trailing whitespace is not part of the reply.
        await chat.AppendMessageAsync(
            conversation.Id,
            MessageRoles.Assistant,
            finalReply.Trim(),
            emotionTag: null,
            cancellationToken,
            containsCrisisPointer: CrisisSafety.ContainsPointer(finalReply.Trim()));

        summaryQueue.Enqueue(conversation.Id);

        yield return ChatStreamChunk.Final(crisisDetected);
    }

    private async Task<ChatReplyRequest> BuildRequestAsync(
        Guid userId,
        UserMode? mode,
        Conversation conversation,
        string emotionTag,
        CancellationToken cancellationToken)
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
            chat.SummaryOf(conversation),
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

    private async Task<bool> SoftCheckInDueAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var lastAskedAt = softCheckIns.LastAskedAt(conversationId);

        if (lastAskedAt is null)
        {
            return true;
        }

        // The message just stored counts, so after the check-in turn itself
        // this is 1 on the next turn: the cooldown is "turns since".
        var turnsSince = await chat.CountUserMessagesAfterAsync(
            conversationId, lastAskedAt.Value, cancellationToken);

        return turnsSince >= options.Value.SoftCheckInCooldownTurns;
    }

    // A classifier that cannot answer must not escalate anything: the turn
    // becomes a neutral one with no tier, and CrisisKeywords still stands.
    private static readonly EmotionClassification NoClassification =
        new(EmotionTags.Neutral, CrisisTiers.None);

    private async Task<EmotionClassification> SafeClassifyAsync(
        Task<EmotionClassification?> classificationTask)
    {
        try
        {
            return await classificationTask ?? NoClassification;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Emotion classification failed; falling back to the neutral response bank.");
            return NoClassification;
        }
    }
}
