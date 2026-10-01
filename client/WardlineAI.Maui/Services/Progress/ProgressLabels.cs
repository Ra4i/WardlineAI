namespace WardlineAI.Maui.Services.Progress;

public static class ProgressLabels
{
    public const string Title = "Статистика";

    public const string Range7d = "7 дни";
    public const string Range30d = "30 дни";
    public const string Range90d = "90 дни";

    public static string RangeLabel(string range) => range switch
    {
        ProgressRanges.SevenDays => Range7d,
        ProgressRanges.ThirtyDays => Range30d,
        ProgressRanges.NinetyDays => Range90d,
        _ => range,
    };

    public const string Streak = "Дни без употреба";
    public const string MoodTrend = "Настроение";
    public const string CompletionRate = "Изпълнени задачи";
    public const string SleepActivity = "Сън и активност";
    public const string Sleep = "Сън";
    public const string Activity = "Активност";

    public const string NotEnoughHistory = "Още няма достатъчно история за тази статистика.";

    public const string NotEnoughForChart = "Още няма достатъчно данни за тази графика.";

    public const string Failed = "Статистиката не можа да се зареди.";
    public const string Retry = "Опитай отново";

    public static string StreakValue(int days) => days == 1 ? "1 ден" : $"{days} дни";
}
