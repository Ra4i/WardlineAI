namespace WardlineAI.Api.Services.Progress;

// Days without use, counted back from the latest snapshot until a day that was
// used or has no answer. The same rule as the client's
// ProgressCalculations.StreakDays, which the dashboard shows;
// ProgressStreakDriftTests keeps the two equal.
public static class ProgressStreak
{
    public static int DaysWithoutUse(IReadOnlyCollection<(DateOnly Date, bool? UsedToday)> days)
    {
        if (days.Count == 0)
        {
            return 0;
        }

        var usedOn = days.ToDictionary(day => day.Date, day => day.UsedToday);
        var cursor = days.Max(day => day.Date);
        var streak = 0;

        while (usedOn.TryGetValue(cursor, out var used) && used == false)
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return streak;
    }
}
