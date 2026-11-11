namespace WardlineAI.Maui.Services.Account;

public sealed class AccountResponse : IEquatable<AccountResponse>
{
    public string UserId { get; init; }
    public string? Username { get; init; }

    public AccountResponse(string userId, string? username)
    {
        UserId = userId;
        Username = username;
    }

    public bool Equals(AccountResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(UserId, other.UserId)
        && EqualityComparer<string?>.Default.Equals(Username, other.Username);

    public override bool Equals(object? obj) => Equals(obj as AccountResponse);

    public override int GetHashCode() => HashCode.Combine(UserId, Username);

    public override string ToString() => $"AccountResponse {{ UserId = {UserId}, Username = {Username} }}";

    public static bool operator ==(AccountResponse? left, AccountResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(AccountResponse? left, AccountResponse? right) => !(left == right);
}
