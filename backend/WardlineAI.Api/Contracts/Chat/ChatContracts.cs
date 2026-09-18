namespace WardlineAI.Api.Contracts.Chat;

// One option ChatHub.GetCurrentTurn/SendMessage offers for the next turn —
// what the client renders as a tappable button, sending the id straight
// back as SendMessage's optionId.
public sealed class ChatOptionResponse : IEquatable<ChatOptionResponse>
{
    public string Id { get; init; }
    public string Label { get; init; }

    public ChatOptionResponse(string id, string label)
    {
        Id = id;
        Label = label;
    }

    public bool Equals(ChatOptionResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Id, other.Id)
        && EqualityComparer<string>.Default.Equals(Label, other.Label);

    public override bool Equals(object? obj) => Equals(obj as ChatOptionResponse);

    public override int GetHashCode() => HashCode.Combine(Id, Label);

    public override string ToString() => $"ChatOptionResponse {{ Id = {Id}, Label = {Label} }}";

    public static bool operator ==(ChatOptionResponse? left, ChatOptionResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ChatOptionResponse? left, ChatOptionResponse? right) => !(left == right);
}

// One turn of the guided conversation, as ChatHub hands it to the client.
// ReplyText and Options are null/empty exactly when IsError is true —
// there is nothing else to show once the AI service could not be reached
// or answered unusably, and it is the client's own wording (never the
// server's) that turns IsError into the calm, worded message and the path
// to crisis resources TASK-018 asks for.
public sealed class ChatTurnResponse : IEquatable<ChatTurnResponse>
{
    public string? ReplyText { get; init; }
    public IReadOnlyList<ChatOptionResponse> Options { get; init; }
    public bool CrisisFlag { get; init; }
    public bool IsError { get; init; }

    public ChatTurnResponse(string? replyText, IReadOnlyList<ChatOptionResponse> options, bool crisisFlag, bool isError)
    {
        ReplyText = replyText;
        Options = options;
        CrisisFlag = crisisFlag;
        IsError = isError;
    }

    public static ChatTurnResponse Ok(string replyText, IReadOnlyList<ChatOptionResponse> options, bool crisisFlag) =>
        new(replyText, options, crisisFlag, false);

    public static ChatTurnResponse Error() => new(null, [], false, true);

    public bool Equals(ChatTurnResponse? other) =>
        other is not null
        && EqualityComparer<string?>.Default.Equals(ReplyText, other.ReplyText)
        && EqualityComparer<IReadOnlyList<ChatOptionResponse>>.Default.Equals(Options, other.Options)
        && EqualityComparer<bool>.Default.Equals(CrisisFlag, other.CrisisFlag)
        && EqualityComparer<bool>.Default.Equals(IsError, other.IsError);

    public override bool Equals(object? obj) => Equals(obj as ChatTurnResponse);

    public override int GetHashCode() => HashCode.Combine(ReplyText, Options, CrisisFlag, IsError);

    public override string ToString() =>
        $"ChatTurnResponse {{ ReplyText = {ReplyText}, Options = {Options}, CrisisFlag = {CrisisFlag}, IsError = {IsError} }}";

    public static bool operator ==(ChatTurnResponse? left, ChatTurnResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ChatTurnResponse? left, ChatTurnResponse? right) => !(left == right);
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
