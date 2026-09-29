namespace WardlineAI.Maui.Services.Chat;

// Mirrors the hub's wire contracts — see the backend's ChatStreamChunk and
// MessageResponse. There is no guided-options concept any more: the
// companion chat is free text only, answered by an in-house dialogue engine
// rather than a decision tree (see the backend's DialogueEngineService), so
// the old ChatOption/optionId turn shape this file used to carry is gone.

// One turn's outcome, once its streamed reply has finished arriving. The
// reply text itself is not carried here — see ChatService.SendMessageAsync,
// which delivers it incrementally through a callback as chunks stream in,
// the same word-by-word effect the backend's ChatTurnOrchestrator produces.
public sealed class ChatTurn : IEquatable<ChatTurn>
{
    public bool CrisisFlag { get; init; }
    public bool IsError { get; init; }

    public ChatTurn(bool crisisFlag, bool isError)
    {
        CrisisFlag = crisisFlag;
        IsError = isError;
    }

    // A failure — the connection itself, or the hub reporting the turn could
    // not complete — surfaces as a ChatTurn with IsError rather than a
    // thrown exception reaching the caller mid-render, so the screen can
    // show its own calm wording and the crisis-resources link in exactly the
    // same place a real reply would have appeared.
    public static ChatTurn Error() => new(crisisFlag: false, isError: true);

    public bool Equals(ChatTurn? other) =>
        other is not null && CrisisFlag == other.CrisisFlag && IsError == other.IsError;

    public override bool Equals(object? obj) => Equals(obj as ChatTurn);

    public override int GetHashCode() => HashCode.Combine(CrisisFlag, IsError);

    public override string ToString() => $"ChatTurn {{ CrisisFlag = {CrisisFlag}, IsError = {IsError} }}";

    public static bool operator ==(ChatTurn? left, ChatTurn? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ChatTurn? left, ChatTurn? right) => !(left == right);
}

// One stored turn, as GetHistory returns it.
public sealed class ChatMessage : IEquatable<ChatMessage>
{
    public string Role { get; init; }
    public string Content { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    public ChatMessage(string role, string content, DateTimeOffset createdAt)
    {
        Role = role;
        Content = content;
        CreatedAt = createdAt;
    }

    public bool Equals(ChatMessage? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Role, other.Role)
        && EqualityComparer<string>.Default.Equals(Content, other.Content)
        && EqualityComparer<DateTimeOffset>.Default.Equals(CreatedAt, other.CreatedAt);

    public override bool Equals(object? obj) => Equals(obj as ChatMessage);

    public override int GetHashCode() => HashCode.Combine(Role, Content, CreatedAt);

    public override string ToString() => $"ChatMessage {{ Role = {Role}, Content = {Content}, CreatedAt = {CreatedAt} }}";

    public static bool operator ==(ChatMessage? left, ChatMessage? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ChatMessage? left, ChatMessage? right) => !(left == right);
}

public static class ChatRoles
{
    public const string User = "user";
    public const string Assistant = "assistant";
}
