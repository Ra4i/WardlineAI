namespace WardlineAI.Api.Contracts.Gamification;

// One of today's assigned challenges, as the dashboard's challenges card
// renders it. Progress and RequiredCount let the client show "1 of 2" for a
// challenge that needs more than one occurrence, without it knowing anything
// about what kind of event is being counted.
public sealed class ChallengeResponse : IEquatable<ChallengeResponse>
{
    public string ChallengeId { get; init; }
    public string Code { get; init; }
    public string Title { get; init; }
    public string? Description { get; init; }
    public bool IsCompleted { get; init; }
    public int Progress { get; init; }
    public int RequiredCount { get; init; }

    public ChallengeResponse(
        string challengeId,
        string code,
        string title,
        string? description,
        bool isCompleted,
        int progress,
        int requiredCount)
    {
        ChallengeId = challengeId;
        Code = code;
        Title = title;
        Description = description;
        IsCompleted = isCompleted;
        Progress = progress;
        RequiredCount = requiredCount;
    }

    public bool Equals(ChallengeResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(ChallengeId, other.ChallengeId)
        && EqualityComparer<string>.Default.Equals(Code, other.Code)
        && EqualityComparer<string>.Default.Equals(Title, other.Title)
        && EqualityComparer<string?>.Default.Equals(Description, other.Description)
        && EqualityComparer<bool>.Default.Equals(IsCompleted, other.IsCompleted)
        && EqualityComparer<int>.Default.Equals(Progress, other.Progress)
        && EqualityComparer<int>.Default.Equals(RequiredCount, other.RequiredCount);

    public override bool Equals(object? obj) => Equals(obj as ChallengeResponse);

    public override int GetHashCode() => HashCode.Combine(ChallengeId, Code, Title, Description, IsCompleted, Progress, RequiredCount);

    public override string ToString() =>
        $"ChallengeResponse {{ ChallengeId = {ChallengeId}, Code = {Code}, Title = {Title}, Description = {Description}, "
        + $"IsCompleted = {IsCompleted}, Progress = {Progress}, RequiredCount = {RequiredCount} }}";

    public static bool operator ==(ChallengeResponse? left, ChallengeResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ChallengeResponse? left, ChallengeResponse? right) => !(left == right);
}
