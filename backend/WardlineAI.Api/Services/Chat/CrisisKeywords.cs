namespace WardlineAI.Api.Services.Chat;

// A small, documented list of Bulgarian phrases that signal acute self-harm
// or overdose risk — ported from ai-service's former app/chat_flow.py
// (TASK-019), which retired along with /chat. This is deliberately not a
// full taxonomy and deliberately biased toward false positives: pointing
// someone who did not need it toward 112 costs one extra sentence in a
// reply; missing someone who did is the failure this list exists to avoid.
//
// A pure, synchronous check on purpose — see CrisisSafety, which enforces
// TASK-019's hard rule from this result rather than from anything the LLM
// itself said, so the guarantee holds even when the LLM is unreachable and
// is testable without a model or a network call in sight.
public static class CrisisKeywords
{
    // Matched as a case-insensitive substring of whatever free text arrives,
    // shared by both personas: a parent describing what their child said is
    // exactly as worth catching as the person in recovery saying it
    // themselves.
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

        // Stem, not a specific conjugation — matches "предозирах",
        // "предозиране", "предозирам" and any other form built on the same root.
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
