namespace WardlineAI.Api.Contracts.Progress;

// The three windows GET /progress accepts. A closed set rather than an
// arbitrary day count: the client offers exactly these three choices, and a
// query string that could ask for any number of days would need its own upper
// bound to keep someone from requesting years of snapshots in one request.
public static class ProgressRanges
{
    public const string SevenDays = "7d";
    public const string ThirtyDays = "30d";
    public const string NinetyDays = "90d";

    public const string Default = ThirtyDays;

    public static readonly string[] All = [SevenDays, ThirtyDays, NinetyDays];

    public static bool IsKnown(string? range) => All.Contains(range);

    // How many days back from today the range covers, inclusive of today.
    public static int Days(string range) => range switch
    {
        SevenDays => 7,
        ThirtyDays => 30,
        NinetyDays => 90,
        _ => throw new ArgumentOutOfRangeException(nameof(range), range, "Unknown range."),
    };
}
