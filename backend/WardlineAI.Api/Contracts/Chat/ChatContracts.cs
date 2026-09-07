using System.Text.Json.Serialization;

namespace WardlineAI.Api.Contracts.Chat;

// One option ChatHub.GetCurrentTurn/SendMessage offers for the next turn —
// what the client renders as a tappable button, sending the id straight
// back as SendMessage's optionId.
public sealed record ChatOptionResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("label")] string Label);

// One turn of the guided conversation, as ChatHub hands it to the client.
// ReplyText and Options are null/empty exactly when IsError is true —
// there is nothing else to show once the AI service could not be reached
// or answered unusably, and it is the client's own wording (never the
// server's) that turns IsError into the calm, worded message and the path
// to crisis resources TASK-018 asks for.
public sealed record ChatTurnResponse(
    [property: JsonPropertyName("replyText")] string? ReplyText,
    [property: JsonPropertyName("options")] IReadOnlyList<ChatOptionResponse> Options,
    [property: JsonPropertyName("crisisFlag")] bool CrisisFlag,
    [property: JsonPropertyName("isError")] bool IsError)
{
    public static ChatTurnResponse Ok(string replyText, IReadOnlyList<ChatOptionResponse> options, bool crisisFlag) =>
        new(replyText, options, crisisFlag, false);

    public static ChatTurnResponse Error() => new(null, [], false, true);
}

// One stored turn, as ChatHub.GetHistory returns it for the chat screen's
// load-on-open.
public sealed record MessageResponse(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt);
