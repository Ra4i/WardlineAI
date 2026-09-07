namespace WardlineAI.Maui.Services.Progress;

// The three windows the Progress screen offers, and the query values GET
// /progress accepts for each — kept as the wire strings themselves rather than
// an enum, since that is exactly what the range selector sends and the API
// echoes back.
public static class ProgressRanges
{
    public const string SevenDays = "7d";
    public const string ThirtyDays = "30d";
    public const string NinetyDays = "90d";

    public const string Default = ThirtyDays;

    public static readonly string[] All = [SevenDays, ThirtyDays, NinetyDays];
}
