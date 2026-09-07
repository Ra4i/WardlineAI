namespace WardlineAI.Maui.Services.Progress;

// The Progress screen's wording, in Bulgarian like the rest of the UI. Same
// arrangement as DiaryLabels: one source, bound from the page, asserted by a
// test where the wording is logic rather than layout.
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

    // The screen as a whole, when nothing has been rolled up for this range at
    // all — the ordinary state for a new account, and never shown as a broken
    // or empty chart.
    public const string NotEnoughHistory = "Още няма достатъчно история за тази статистика.";

    // One chart's own data is too sparse to say something, even though the
    // screen overall has some history to show. A mood trend needs more than
    // one point to be a trend; the streak and the completion bars do not, so
    // this is only ever shown per chart, not for the whole screen.
    public const string NotEnoughForChart = "Още няма достатъчно данни за тази графика.";

    public const string Failed = "Статистиката не можа да се зареди.";
    public const string Retry = "Опитай отново";

    public static string StreakValue(int days) => days == 1 ? "1 ден" : $"{days} дни";
}
