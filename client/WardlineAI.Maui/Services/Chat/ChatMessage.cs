namespace WardlineAI.Maui.Services.Chat;

// Mirrors the hub's wire contracts — see the backend's ChatOptionResponse,
// ChatTurnResponse and MessageResponse.

// One button the person can tap to continue the guided conversation.
public sealed class ChatOption : IEquatable<ChatOption>
{
    public string Id { get; init; }
    public string Label { get; init; }

    public ChatOption(string id, string label)
    {
        Id = id;
        Label = label;
    }

    public bool Equals(ChatOption? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Id, other.Id)
        && EqualityComparer<string>.Default.Equals(Label, other.Label);

    public override bool Equals(object? obj) => Equals(obj as ChatOption);

    public override int GetHashCode() => HashCode.Combine(Id, Label);

    public override string ToString() => $"ChatOption {{ Id = {Id}, Label = {Label} }}";

    public static bool operator ==(ChatOption? left, ChatOption? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ChatOption? left, ChatOption? right) => !(left == right);
}

// One turn of the guided conversation — GetCurrentTurn's answer, and
// SendMessage's. ReplyText and Options are null/empty exactly when IsError
// is true, which is the hub's signal that the AI service could not answer —
// the wording shown for that is this app's own, never the server's.
public sealed class ChatTurn : IEquatable<ChatTurn>
{
    public string? ReplyText { get; init; }
    public IReadOnlyList<ChatOption> Options { get; init; }
    public bool CrisisFlag { get; init; }
    public bool IsError { get; init; }

    public ChatTurn(string? replyText, IReadOnlyList<ChatOption> options, bool crisisFlag, bool isError)
    {
        ReplyText = replyText;
        Options = options;
        CrisisFlag = crisisFlag;
        IsError = isError;
    }

    public static ChatTurn Error() => new(null, [], false, true);

    public bool Equals(ChatTurn? other) =>
        other is not null
        && EqualityComparer<string?>.Default.Equals(ReplyText, other.ReplyText)
        && EqualityComparer<IReadOnlyList<ChatOption>>.Default.Equals(Options, other.Options)
        && EqualityComparer<bool>.Default.Equals(CrisisFlag, other.CrisisFlag)
        && EqualityComparer<bool>.Default.Equals(IsError, other.IsError);

    public override bool Equals(object? obj) => Equals(obj as ChatTurn);

    public override int GetHashCode() => HashCode.Combine(ReplyText, Options, CrisisFlag, IsError);

    public override string ToString() =>
        $"ChatTurn {{ ReplyText = {ReplyText}, Options = {Options}, CrisisFlag = {CrisisFlag}, IsError = {IsError} }}";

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
