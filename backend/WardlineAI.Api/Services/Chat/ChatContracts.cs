using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.Chat;

// The wire shapes exchanged with the AI service's POST /chat — see
// AiServiceClient.AdvanceChatAsync and, on the other side, app/main.py and
// app/chat_flow.py. Fields are snake_case here, unlike every other AI
// service contract in this file — see ChatTurnRequest in app/main.py for
// why: this pairing exists solely between this backend and the AI service,
// with no established camelCase convention to match.

public sealed class ChatTurnRequest : IEquatable<ChatTurnRequest>
{
    [JsonPropertyName("persona")] public string Persona { get; init; }
    [JsonPropertyName("current_node_id")] public string? CurrentNodeId { get; init; }
    [JsonPropertyName("option_id")] public string? OptionId { get; init; }
    [JsonPropertyName("free_text")] public string? FreeText { get; init; }

    public ChatTurnRequest(string persona, string? currentNodeId, string? optionId, string? freeText)
    {
        Persona = persona;
        CurrentNodeId = currentNodeId;
        OptionId = optionId;
        FreeText = freeText;
    }

    public bool Equals(ChatTurnRequest? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Persona, other.Persona)
        && EqualityComparer<string?>.Default.Equals(CurrentNodeId, other.CurrentNodeId)
        && EqualityComparer<string?>.Default.Equals(OptionId, other.OptionId)
        && EqualityComparer<string?>.Default.Equals(FreeText, other.FreeText);

    public override bool Equals(object? obj) => Equals(obj as ChatTurnRequest);

    public override int GetHashCode() => HashCode.Combine(Persona, CurrentNodeId, OptionId, FreeText);

    public override string ToString() =>
        $"ChatTurnRequest {{ Persona = {Persona}, CurrentNodeId = {CurrentNodeId}, OptionId = {OptionId}, FreeText = {FreeText} }}";

    public static bool operator ==(ChatTurnRequest? left, ChatTurnRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ChatTurnRequest? left, ChatTurnRequest? right) => !(left == right);
}

public sealed class ChatFlowOption : IEquatable<ChatFlowOption>
{
    [JsonPropertyName("id")] public string Id { get; init; }
    [JsonPropertyName("label")] public string Label { get; init; }

    public ChatFlowOption(string id, string label)
    {
        Id = id;
        Label = label;
    }

    public bool Equals(ChatFlowOption? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Id, other.Id)
        && EqualityComparer<string>.Default.Equals(Label, other.Label);

    public override bool Equals(object? obj) => Equals(obj as ChatFlowOption);

    public override int GetHashCode() => HashCode.Combine(Id, Label);

    public override string ToString() =>
        $"ChatFlowOption {{ Id = {Id}, Label = {Label} }}";

    public static bool operator ==(ChatFlowOption? left, ChatFlowOption? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ChatFlowOption? left, ChatFlowOption? right) => !(left == right);
}

public sealed class ChatTurnResult : IEquatable<ChatTurnResult>
{
    [JsonPropertyName("reply_text")] public string ReplyText { get; init; }
    [JsonPropertyName("options")] public IReadOnlyList<ChatFlowOption> Options { get; init; }
    [JsonPropertyName("next_node_id")] public string NextNodeId { get; init; }
    [JsonPropertyName("emotion_tag")] public string? EmotionTag { get; init; }
    [JsonPropertyName("crisis_flag")] public bool CrisisFlag { get; init; }

    public ChatTurnResult(string replyText, IReadOnlyList<ChatFlowOption> options, string nextNodeId, string? emotionTag, bool crisisFlag)
    {
        ReplyText = replyText;
        Options = options;
        NextNodeId = nextNodeId;
        EmotionTag = emotionTag;
        CrisisFlag = crisisFlag;
    }

    public bool Equals(ChatTurnResult? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(ReplyText, other.ReplyText)
        && EqualityComparer<IReadOnlyList<ChatFlowOption>>.Default.Equals(Options, other.Options)
        && EqualityComparer<string>.Default.Equals(NextNodeId, other.NextNodeId)
        && EqualityComparer<string?>.Default.Equals(EmotionTag, other.EmotionTag)
        && EqualityComparer<bool>.Default.Equals(CrisisFlag, other.CrisisFlag);

    public override bool Equals(object? obj) => Equals(obj as ChatTurnResult);

    public override int GetHashCode() => HashCode.Combine(ReplyText, Options, NextNodeId, EmotionTag, CrisisFlag);

    public override string ToString() =>
        $"ChatTurnResult {{ ReplyText = {ReplyText}, Options = {Options}, NextNodeId = {NextNodeId}, "
        + $"EmotionTag = {EmotionTag}, CrisisFlag = {CrisisFlag} }}";

    public static bool operator ==(ChatTurnResult? left, ChatTurnResult? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ChatTurnResult? left, ChatTurnResult? right) => !(left == right);
}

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
