using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.Chat;

// The wire shapes exchanged with the AI service's POST /chat — see
// AiServiceClient.AdvanceChatAsync and, on the other side, app/main.py and
// app/chat_flow.py. Fields are snake_case here, unlike every other AI
// service contract in this file — see ChatTurnRequest in app/main.py for
// why: this pairing exists solely between this backend and the AI service,
// with no established camelCase convention to match.

public sealed record ChatTurnRequest(
    [property: JsonPropertyName("persona")] string Persona,
    [property: JsonPropertyName("current_node_id")] string? CurrentNodeId,
    [property: JsonPropertyName("option_id")] string? OptionId,
    [property: JsonPropertyName("free_text")] string? FreeText);

public sealed record ChatFlowOption(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("label")] string Label);

public sealed record ChatTurnResult(
    [property: JsonPropertyName("reply_text")] string ReplyText,
    [property: JsonPropertyName("options")] IReadOnlyList<ChatFlowOption> Options,
    [property: JsonPropertyName("next_node_id")] string NextNodeId,
    [property: JsonPropertyName("emotion_tag")] string? EmotionTag,
    [property: JsonPropertyName("crisis_flag")] bool CrisisFlag);

// Which flow the AI service speaks with — see app/chat_flow.py's own
// SUPPORTED_PERSONAS. Kept as the one place that maps a UserMode to a
// persona string, so ChatService and anything else that needs the mapping
// read it from here rather than each spelling out its own switch.
public static class ChatPersonas
{
    public const string Psychologist = "psychologist";
    public const string Parent = "parent";

    // Friend mode and an unset mode both fall back to the psychologist
    // persona — TASK-020 only adds a parent flow, not a friend one.
    public static string ForMode(UserMode? mode) => mode switch
    {
        UserMode.Parent => Parent,
        _ => Psychologist,
    };
}
