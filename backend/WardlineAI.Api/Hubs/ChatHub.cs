using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using WardlineAI.Api.Authentication;
using WardlineAI.Api.Contracts.Chat;
using WardlineAI.Api.Entities.Chat;
using WardlineAI.Api.Services;
using WardlineAI.Api.Services.Chat;

namespace WardlineAI.Api.Hubs;

// The 24/7 companion chat's transport — TASK-018 (psychologist) and
// TASK-020 (parent), both on this one hub: WardlineAI runs no external LLM,
// so every reply this hub relays is a lookup into the AI service's flow
// data (app/chat_flow.py), never anything generated. This file only moves
// turns between the client and that lookup, and persists what happened;
// which persona speaks and what it says both live outside this file — the
// persona in the caller's own stored mode, what it says in the flow data.
//
// [Authorize] here is exactly what it is on a controller: a connection
// without a valid session token never reaches a hub method at all, which is
// what makes "an unauthenticated hub connection is rejected" true without
// this file having to check for it itself.
[Authorize(AuthorizationPolicies.AnonymousSession)]
public sealed class ChatHub(
    ChatService chat,
    AiServiceClient aiService,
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

    // What the guided conversation looks like right now, without moving it
    // forward or persisting anything: the options a freshly opened or
    // resumed screen needs to render beneath whatever GetHistory's last row
    // already showed. Safe to call as often as the client likes — an
    // unstarted conversation reads as the flow's own start node.
    public async Task<ChatTurnResponse> GetCurrentTurn()
    {
        var cancellationToken = Context.ConnectionAborted;
        var userId = Context.User!.GetUserId();

        var conversation = await chat.FindActiveConversationAsync(userId, cancellationToken);
        var persona = await chat.ResolvePersonaAsync(userId, cancellationToken);

        var turn = await aiService.AdvanceChatAsync(
            persona, conversation?.CurrentNodeId, optionId: null, freeText: null, cancellationToken);

        return turn is null
            ? ChatTurnResponse.Error()
            : ChatTurnResponse.Ok(turn.ReplyText, ToOptions(turn.Options), turn.CrisisFlag);
    }

    // One turn: stores what the person said — an offered option's label, or
    // free text they typed — asks the flow engine what comes next, and
    // stores its reply. Exactly one of optionId/freeText is meaningful to
    // the AI service; the client sends optionId for a tapped button and
    // leaves it null for free text, with text carrying what to display and
    // persist either way.
    //
    // No CancellationToken parameter: SignalR only auto-supplies one — bound
    // to the connection's own lifetime — on streaming hub methods. This one
    // returns a plain Task, so Context.ConnectionAborted is used directly
    // instead of asking every caller to pass an argument for it.
    public async Task<ChatTurnResponse> SendMessage(string text, string? optionId)
    {
        var cancellationToken = Context.ConnectionAborted;
        var userId = Context.User!.GetUserId();

        if (string.IsNullOrWhiteSpace(text))
        {
            return ChatTurnResponse.Error();
        }

        // TASK-032: message-level throttling — see ChatRateLimiter for why
        // this cannot be the ASP.NET Core rate-limiting middleware, which
        // only governs the hub's initial HTTP connection request. A
        // throttled call reads to the client exactly like any other chat
        // failure: IsError=true, with the client owning the calm wording —
        // see ChatTurnResponse.
        if (!rateLimiter.TryAcquire(userId))
        {
            return ChatTurnResponse.Error();
        }

        var conversation = await chat.GetOrCreateActiveConversationAsync(userId, cancellationToken);
        var persona = await chat.ResolvePersonaAsync(userId, cancellationToken);

        // Free text is only what this counts as free text when there is no
        // option id: a tapped button's label is not something to run the
        // crisis check against, it is one of a small set of phrases this
        // backend itself offered a moment ago.
        var freeText = optionId is null ? text : null;

        var turn = await aiService.AdvanceChatAsync(
            persona, conversation.CurrentNodeId, optionId, freeText, cancellationToken);

        if (turn is null)
        {
            return ChatTurnResponse.Error();
        }

        await chat.AppendMessageAsync(
            conversation.Id, MessageRoles.User, text, turn.EmotionTag, cancellationToken);
        await chat.AppendMessageAsync(
            conversation.Id, MessageRoles.Assistant, turn.ReplyText, emotionTag: null, cancellationToken);
        await chat.SetCurrentNodeIdAsync(conversation.Id, turn.NextNodeId, cancellationToken);

        return ChatTurnResponse.Ok(turn.ReplyText, ToOptions(turn.Options), turn.CrisisFlag);
    }

    private static IReadOnlyList<ChatOptionResponse> ToOptions(IReadOnlyList<ChatFlowOption> options) =>
        [.. options.Select(option => new ChatOptionResponse(option.Id, option.Label))];

    public override Task OnConnectedAsync()
    {
        logger.LogDebug("Chat connection {ConnectionId} opened for user {UserId}.",
            Context.ConnectionId, Context.User?.GetUserId());

        return base.OnConnectedAsync();
    }
}
