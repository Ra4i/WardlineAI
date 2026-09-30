namespace WardlineAI.Api.Services.Chat;

public static class CrisisKeywords
{
    private static readonly string[] Keywords =
    [
        "самоубийство",
        "самоубия",
        "да се убия",
        "искам да умра",
        "не искам да живея",
        "не искам да съм жив",
        "да си отида завинаги",
        "да сложа край на всичко",
        "да свърша с живота си",

        "предозир",

        "да се нараня",
        "да си навредя",
        "порязвам се",
        "режа се",
    ];

    public static bool IsCrisis(string? freeText)
    {
        if (string.IsNullOrWhiteSpace(freeText))
        {
            return false;
        }

        var lowered = freeText.ToLowerInvariant();

        return Keywords.Any(keyword => lowered.Contains(keyword, StringComparison.Ordinal));
    }
}
