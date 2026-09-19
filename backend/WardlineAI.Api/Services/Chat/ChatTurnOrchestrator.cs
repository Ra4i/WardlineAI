using System.Runtime.CompilerServices;
using System.Text;
using WardlineAI.Api.Contracts.Chat;

namespace WardlineAI.Api.Services.Chat;

// Runs one turn of the companion chat end to end: streams the LLM's reply,
// enforces TASK-019's crisis-resources rule regardless of what the LLM said
// or whether it could be reached at all, tags the user's own message with
// the trained emotion classifier (TASK-034), and persists both sides —
// all before ChatHub.SendMessage's stream to the client ends.
//
// Kept out of ChatHub for the same reason ChatService is: a hub method that
// is also an async iterator is already awkward enough to read without this
// much branching living in it too.
public sealed class ChatTurnOrchestrator(
    ChatService chat,
    LlmChatService llm,
    AiServiceClient aiService,
    ILogger<ChatTurnOrchestrator> logger)
{
    private const string NeutralEmotionTag = "neutral";

    public async IAsyncEnumerable<ChatStreamChunk> RunTurnAsync(
        Guid userId, string text, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var conversation = await chat.GetOrCreateActiveConversationAsync(userId, cancellationToken);
        var mode = await chat.ResolveModeAsync(userId, cancellationToken);
        var history = await chat.HistoryAsync(conversation.Id, cancellationToken);

        // Computed once, up front, from the message itself — a pure,
        // synchronous check (CrisisKeywords) rather than anything read back
        // from the LLM, so the rule below holds however the call to it goes.
        var crisisDetected = CrisisKeywords.IsCrisis(text);
        var systemPrompt = ChatSystemPrompts.ForMode(mode);

        // Classifying the message's emotion is a separate call to ai-service
        // (TASK-034) and is not on the critical path to the reply: it is
        // started now, alongside the LLM call below, rather than after it,
        // so a slow or failed classification never delays a word of the
        // streamed reply — see SafeEmotionTagAsync for the "never block"
        // half of that promise.
        var emotionTask = aiService.ClassifyEmotionAsync(text, cancellationToken);

        var reply = new StringBuilder();
        var failed = false;

        var enumerator = llm.StreamReplyAsync(systemPrompt, history, text, cancellationToken)
            .GetAsyncEnumerator(cancellationToken);

        try
        {
            while (true)
            {
                string? delta = null;
                var hasNext = false;

                // MoveNextAsync is the one call in this loop that can throw
                // — a network failure, a bad status, a malformed stream —
                // and it is deliberately isolated in its own try/catch with
                // no `yield return` inside it: a `yield return` is not
                // allowed inside a try block that has a catch clause, so the
                // chunk below is yielded from the outer, catch-free try
                // instead.
                try
                {
                    hasNext = await enumerator.MoveNextAsync();

                    if (hasNext)
                    {
                        delta = enumerator.Current;
                    }
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "The LLM provider could not be reached to advance a chat turn.");
                    failed = true;
                }

                if (failed || !hasNext)
                {
                    break;
                }

                reply.Append(delta);
                yield return ChatStreamChunk.Delta(delta!);
            }
        }
        finally
        {
            await enumerator.DisposeAsync();
        }

        if (failed && !crisisDetected)
        {
            // The ordinary failure path: nothing usable came back, and
            // there is no safety obligation riding on this specific reply —
            // the client shows its own calm, worded failure and the way to
            // crisis resources it always offers, never this server's own
            // wording. See ChatStreamChunk.
            yield return ChatStreamChunk.Error();
            yield break;
        }

        // TASK-019's hard rule, from here down: whatever happened above,
        // someone whose message tripped the crisis check is never left with
        // less than a pointer to 112 — a persona-appropriate one standing
        // alone when the LLM could not be reached at all, or appended to
        // whatever it did say when it could. Never dependent on the LLM's
        // own reply having mentioned one — see CrisisSafety's own header for
        // why that would be the wrong kind of guarantee to build here.
        var finalReply = failed
            ? CrisisSafety.PointerFor(mode)
            : CrisisSafety.EnsureCrisisPointer(reply.ToString(), crisisDetected, mode);

        var alreadyStreamed = failed ? string.Empty : reply.ToString();
        var remainder = finalReply[alreadyStreamed.Length..];

        if (remainder.Length > 0)
        {
            yield return ChatStreamChunk.Delta(remainder);
        }

        var emotionTag = await SafeEmotionTagAsync(emotionTask);

        await chat.AppendMessageAsync(conversation.Id, MessageRoles.User, text, emotionTag, cancellationToken);
        await chat.AppendMessageAsync(conversation.Id, MessageRoles.Assistant, finalReply, null, cancellationToken);

        yield return ChatStreamChunk.Final(crisisDetected);
    }

    // Emotion classification failing must never fail — or even delay past
    // what the reply itself already took — a turn that otherwise succeeded.
    // A neutral tag is the honest answer for "no reading was available",
    // the same reading a row from before TASK-034 existed carries.
    private async Task<string> SafeEmotionTagAsync(Task<string?> emotionTask)
    {
        try
        {
            return await emotionTask ?? NeutralEmotionTag;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Emotion classification failed; tagging the message neutral instead.");
            return NeutralEmotionTag;
        }
    }
}
