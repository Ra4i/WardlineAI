using System.Text.Json.Serialization;

namespace WardlineAI.Maui.Services.Chat;

// Mirrors the hub's wire contracts — see the backend's ChatOptionResponse,
// ChatTurnResponse and MessageResponse.

// One button the person can tap to continue the guided conversation.
public sealed record ChatOption(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("label")] string Label);

// One turn of the guided conversation — GetCurrentTurn's answer, and
// SendMessage's. ReplyText and Options are null/empty exactly when IsError
// is true, which is the hub's signal that the AI service could not answer —
// the wording shown for that is this app's own, never the server's.
public sealed record ChatTurn(
    [property: JsonPropertyName("replyText")] string? ReplyText,
    [property: JsonPropertyName("options")] IReadOnlyList<ChatOption> Options,
    [property: JsonPropertyName("crisisFlag")] bool CrisisFlag,
    [property: JsonPropertyName("isError")] bool IsError)
{
    public static ChatTurn Error() => new(null, [], false, true);
}

// One stored turn, as GetHistory returns it.
public sealed record ChatMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt);

public static class ChatRoles
{
    public const string User = "user";
    public const string Assistant = "assistant";
}
