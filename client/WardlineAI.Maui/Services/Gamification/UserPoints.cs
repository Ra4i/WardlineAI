namespace WardlineAI.Maui.Services.Gamification;

public sealed class UserPoints : IEquatable<UserPoints>
{
    public int TotalPoints { get; init; }
    public int Level { get; init; }

    public UserPoints(int totalPoints, int level)
    {
        TotalPoints = totalPoints;
        Level = level;
    }

    public bool Equals(UserPoints? other) =>
        other is not null
        && EqualityComparer<int>.Default.Equals(TotalPoints, other.TotalPoints)
        && EqualityComparer<int>.Default.Equals(Level, other.Level);

    public override bool Equals(object? obj) => Equals(obj as UserPoints);

    public override int GetHashCode() => HashCode.Combine(TotalPoints, Level);

    public override string ToString() => $"UserPoints {{ TotalPoints = {TotalPoints}, Level = {Level} }}";

    public static bool operator ==(UserPoints? left, UserPoints? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(UserPoints? left, UserPoints? right) => !(left == right);
}
