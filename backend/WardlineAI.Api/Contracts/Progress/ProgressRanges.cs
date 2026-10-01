namespace WardlineAI.Api.Contracts.Progress;

public static class ProgressRanges
{
    public const string SevenDays = "7d";
    public const string ThirtyDays = "30d";
    public const string NinetyDays = "90d";

    public const string Default = ThirtyDays;

    public static readonly string[] All = [SevenDays, ThirtyDays, NinetyDays];

    public static bool IsKnown(string? range) => All.Contains(range);

    public static int Days(string range) => range switch
    {
        SevenDays => 7,
        ThirtyDays => 30,
        NinetyDays => 90,
        _ => throw new ArgumentOutOfRangeException(nameof(range), range, "Unknown range."),
    };
}
