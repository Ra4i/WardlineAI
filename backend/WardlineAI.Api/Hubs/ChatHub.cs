using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.Chat;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Hubs;

[Authorize(AuthorizationPolicies.AnonymousSession)]
public sealed class ChatHub(
    ChatService chat,
    ChatTurnOrchestrator orchestrator,
    ChatRateLimiter rateLimiter,
    ILogger<ChatHub> logger) : Hub
{
    // The open conversation for the caller's current persona: reopening the
    // chat, or restarting the app, resumes it.
    public async Task<IReadOnlyList<MessageResponse>> GetHistory()
    {
        var cancellationToken = Context.ConnectionAborted;
        var userId = Context.User!.GetUserId();

        var mode = await chat.ResolveModeAsync(userId, cancellationToken);
        var conversation = await chat.FindActiveConversationAsync(userId, mode, cancellationToken);

        if (conversation is null)
        {
            return [];
        }

        var history = await chat.HistoryAsync(conversation.Id, cancellationToken);

        return [.. history.Select(message =>
            new MessageResponse(message.Role, message.Content, message.CreatedAt))];
    }

    // Only on the user's explicit request: ends the current persona's
    // conversation, so the next message starts a new one with no history.
    public async Task StartNewConversation()
    {
        var cancellationToken = Context.ConnectionAborted;
        var userId = Context.User!.GetUserId();

        var mode = await chat.ResolveModeAsync(userId, cancellationToken);

        await chat.EndActiveConversationAsync(userId, mode, cancellationToken);
    }

    public async IAsyncEnumerable<ChatStreamChunk> SendMessage(
        string text, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var userId = Context.User!.GetUserId();

        if (string.IsNullOrWhiteSpace(text))
        {
            yield return ChatStreamChunk.Error();
            yield break;
        }

        // The user id comes from the session token, never from the client, so
        // the limit and the conversation cannot be spoofed.
        if (!rateLimiter.TryAcquire(userId))
        {
            yield return ChatStreamChunk.Error();
            yield break;
        }

        await foreach (var chunk in orchestrator.RunTurnAsync(userId, text, cancellationToken))
        {
            yield return chunk;
        }
    }

    public override Task OnConnectedAsync()
    {
        logger.LogDebug("Chat connection {ConnectionId} opened for user {UserId}.",
            Context.ConnectionId, Context.User?.GetUserId());

        return base.OnConnectedAsync();
    }
}
