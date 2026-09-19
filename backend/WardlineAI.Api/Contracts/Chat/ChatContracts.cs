namespace WardlineAI.Api.Contracts.Chat;

// One piece of ChatHub.SendMessage's streamed reply, as the LLM provider's
// own response arrives token by token — see ChatTurnOrchestrator.
//
// TextDelta carries text to append on every chunk up to and including the
// crisis pointer CrisisSafety may add (see ChatTurnOrchestrator); it is null
// only on the final chunk, once there is nothing left to append. IsFinal
// marks the last chunk of a turn — CrisisFlag and IsError are only
// meaningful there, since neither is known until the turn is over. IsError
// is the client's cue for the same calm, worded failure and pointer to
// crisis resources TASK-018 always asked for — never the server's own
// wording.
public sealed record ChatStreamChunk(string? TextDelta, bool IsFinal, bool CrisisFlag, bool IsError)
{
    public static ChatStreamChunk Delta(string text) => new(text, IsFinal: false, CrisisFlag: false, IsError: false);

    public static ChatStreamChunk Final(bool crisisFlag) => new(null, IsFinal: true, crisisFlag, IsError: false);

    public static ChatStreamChunk Error() => new(null, IsFinal: true, CrisisFlag: false, IsError: true);
}

// One stored turn, as ChatHub.GetHistory returns it for the chat screen's
// load-on-open.
public sealed class MessageResponse : IEquatable<MessageResponse>
{
    public string Role { get; init; }
    public string Content { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    public MessageResponse(string role, string content, DateTimeOffset createdAt)
    {
        Role = role;
        Content = content;
        CreatedAt = createdAt;
    }

    public bool Equals(MessageResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Role, other.Role)
        && EqualityComparer<string>.Default.Equals(Content, other.Content)
        && EqualityComparer<DateTimeOffset>.Default.Equals(CreatedAt, other.CreatedAt);

    public override bool Equals(object? obj) => Equals(obj as MessageResponse);

    public override int GetHashCode() => HashCode.Combine(Role, Content, CreatedAt);

    public override string ToString() => $"MessageResponse {{ Role = {Role}, Content = {Content}, CreatedAt = {CreatedAt} }}";

    public static bool operator ==(MessageResponse? left, MessageResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(MessageResponse? left, MessageResponse? right) => !(left == right);
}
