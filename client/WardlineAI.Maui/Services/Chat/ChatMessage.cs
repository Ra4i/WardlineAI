namespace WardlineAI.Maui.Services.Chat;

public sealed class ChatTurn : IEquatable<ChatTurn>
{
    public bool CrisisFlag { get; init; }
    public bool IsError { get; init; }

    public ChatTurn(bool crisisFlag, bool isError)
    {
        CrisisFlag = crisisFlag;
        IsError = isError;
    }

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
