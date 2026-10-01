namespace WardlineAI.Api.Entities.Diary;

using UserEntity = WardlineAI.Api.Entities.User;

public class DiaryInsights
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Status { get; set; } = DiaryInsightStatuses.NotEnoughData;

    public int EntryCount { get; set; }
    public int MinimumEntries { get; set; }

    public DiaryInsightSet Insights { get; set; } = DiaryInsightSet.Empty;

    public DateTimeOffset GeneratedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public UserEntity User { get; set; } = null!;

    public bool IsStaleAt(DateTimeOffset now, TimeSpan interval) =>
        GeneratedAt <= now - interval;
}

public static class DiaryInsightStatuses
{
    public const string Ok = "ok";

    public const string NotEnoughData = "not_enough_data";

    public static readonly string[] All = [Ok, NotEnoughData];

    public static bool IsKnown(string? status) => All.Contains(status);
}
