namespace WardlineAI.Api.Contracts.Chat;

public sealed record ChatStreamChunk(string? TextDelta, bool IsFinal, bool CrisisFlag, bool IsError)
{
    public static ChatStreamChunk Delta(string text) => new(text, IsFinal: false, CrisisFlag: false, IsError: false);

    public static ChatStreamChunk Final(bool crisisFlag) => new(null, IsFinal: true, crisisFlag, IsError: false);

    public static ChatStreamChunk Error() => new(null, IsFinal: true, CrisisFlag: false, IsError: true);
}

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
