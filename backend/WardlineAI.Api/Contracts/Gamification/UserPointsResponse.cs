namespace WardlineAI.Api.Contracts.Gamification;

// Level, LevelTitle and PointsToNextLevel are all derived from TotalPoints by
// GamificationLevels — TASK-028's thresholds live there, not here.
// PointsToNextLevel is null at the last threshold: there is nothing further
// to close.
public sealed class UserPointsResponse : IEquatable<UserPointsResponse>
{
    public int TotalPoints { get; init; }
    public int Level { get; init; }
    public string LevelTitle { get; init; }
    public int? PointsToNextLevel { get; init; }

    public UserPointsResponse(int totalPoints, int level, string levelTitle, int? pointsToNextLevel)
    {
        TotalPoints = totalPoints;
        Level = level;
        LevelTitle = levelTitle;
        PointsToNextLevel = pointsToNextLevel;
    }

    public bool Equals(UserPointsResponse? other) =>
        other is not null
        && EqualityComparer<int>.Default.Equals(TotalPoints, other.TotalPoints)
        && EqualityComparer<int>.Default.Equals(Level, other.Level)
        && EqualityComparer<string>.Default.Equals(LevelTitle, other.LevelTitle)
        && EqualityComparer<int?>.Default.Equals(PointsToNextLevel, other.PointsToNextLevel);

    public override bool Equals(object? obj) => Equals(obj as UserPointsResponse);

    public override int GetHashCode() => HashCode.Combine(TotalPoints, Level, LevelTitle, PointsToNextLevel);

    public override string ToString() =>
        $"UserPointsResponse {{ TotalPoints = {TotalPoints}, Level = {Level}, LevelTitle = {LevelTitle}, "
        + $"PointsToNextLevel = {PointsToNextLevel} }}";

    public static bool operator ==(UserPointsResponse? left, UserPointsResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(UserPointsResponse? left, UserPointsResponse? right) => !(left == right);
}
