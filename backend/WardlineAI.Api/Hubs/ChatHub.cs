using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.Chat;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Hubs;

// The 24/7 companion chat's transport — TASK-018 (psychologist) and
// TASK-020 (parent), both on this one hub, now driven by an in-house
// dialogue engine (see DialogueEngineService) that selects a canned reply
// from a curated bank instead of calling an LLM provider or relaying to
// ai-service's retired POST /chat. This file only moves a streamed reply
// between the client and ChatTurnOrchestrator, which owns everything about
// what a turn actually does; which persona speaks lives in the caller's own
// stored mode, read by ChatService.ResolveModeAsync, never a value the
// client can choose.
//
// [Authorize] here is exactly what it is on a controller: a connection
// without a valid session token never reaches a hub method at all, which is
// what makes "an unauthenticated hub connection is rejected" true without
// this file having to check for it itself.
[Authorize(AuthorizationPolicies.AnonymousSession)]
public sealed class ChatHub(
    ChatService chat,
    ChatTurnOrchestrator orchestrator,
    ChatRateLimiter rateLimiter,
    ILogger<ChatHub> logger) : Hub
{
    // The screen's load-on-open: everything the caller's own ongoing
    // conversation holds, oldest first. Never creates a conversation — a
    // person who has never chatted before sees an empty history, and
    // starting one is SendMessage's job alone.
    public async Task<IReadOnlyList<MessageResponse>> GetHistory()
    {
        var cancellationToken = Context.ConnectionAborted;
        var userId = Context.User!.GetUserId();

        var conversation = await chat.FindActiveConversationAsync(userId, cancellationToken);

        if (conversation is null)
        {
            return [];
        }

        var history = await chat.HistoryAsync(conversation.Id, cancellationToken);

        return [.. history.Select(message => new MessageResponse(message.Role, message.Content, message.CreatedAt))];
    }

    // One turn: stores what the person typed, streams the assistant's reply
    // back chunk by chunk as the dialogue engine produces them, and stores
    // the finished reply once the stream ends. A CancellationToken parameter is
    // fine here, unlike on an ordinary Task-returning hub method — SignalR
    // auto-supplies one, bound to the connection's own lifetime, on any
    // streaming hub method, which is exactly what an async iterator like
    // this one is.
    public async IAsyncEnumerable<ChatStreamChunk> SendMessage(
        string text, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var userId = Context.User!.GetUserId();

        if (string.IsNullOrWhiteSpace(text))
        {
            yield return ChatStreamChunk.Error();
            yield break;
        }

        // TASK-032: message-level throttling — see ChatRateLimiter for why
        // this cannot be the ASP.NET Core rate-limiting middleware, which
        // only governs the hub's initial HTTP connection request. A
        // throttled call reads to the client exactly like any other chat
        // failure: IsError=true, with the client owning the calm wording —
        // see ChatStreamChunk.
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
