namespace WardlineAI.Maui.Services.Progress;

public static class ProgressRanges
{
    public const string SevenDays = "7d";
    public const string ThirtyDays = "30d";
    public const string NinetyDays = "90d";

    public const string Default = ThirtyDays;

    public static readonly string[] All = [SevenDays, ThirtyDays, NinetyDays];
}
