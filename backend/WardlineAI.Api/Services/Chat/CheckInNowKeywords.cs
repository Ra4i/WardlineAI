using System.Text.RegularExpressions;

namespace WardlineAI.Api.Services.Chat;

// Phrases worth one gentle question straight away, but NOT the crisis
// response. The words in them are genuinely dual-use — razors, rope, a count
// of pills — so a wrong hit has to cost nothing more than a check-in someone
// can ignore:
//
//   "Купих си нов бръснач."                          shaving
//   "Взех въже за катерене."                         climbing
//   "Колко хапчета трябва да пия за главоболие?"      a headache
//
// Each of those matches here on purpose. None of them may reach full crisis
// mode, which is why these patterns live apart from CrisisKeywords: a 112
// pointer on a shaving purchase is its own harm, while a question about how
// someone is doing costs nothing if it was the wrong read.
//
// A match appends the check-in variant that names the crisis-resources button
// and ignores the soft tier's cooldown (ChatTurnOrchestrator): the point is to
// put the way to help in front of someone now, not on some later turn.
//
// One exception escalates — see IsCrisisEscalation.
public static partial class CheckInNowKeywords
{
    // How many pills are needed. Dose probing, but also every ordinary
    // question about medication, which is why it only asks for a check-in.
    private static readonly Regex[] PillCountPatterns =
    [
        Rx(@"колко\s+(?:хапчет\w*|таблетк\w*)[^.!?]{0,30}(?:стигат|нужни|трябват|трябва)"),
    ];

    // Acquiring something that can be a means, or a tool, or a hobby.
    private static readonly Regex[] MeansPatterns =
    [
        Rx(@"(?:намерих|взех|скрих|купих|приготвих)[^.!?]{0,20}(?:въже|ножче|бръснач|примка)"),
    ];

    // Finality: wanting not to wake up, or for something to last forever.
    // On their own these are ordinary — "Искам да спя завинаги, толкова съм
    // уморен." is tiredness — so they never escalate anything by themselves.
    private static readonly Regex FinalityMarkers =
        Rx(@"завинаги|да не се събудя");

    private static Regex Rx(string pattern) => new(pattern, RegexOptions.CultureInvariant);

    // Normalized the same way CrisisKeywords normalizes, so a line break or a
    // double space inside a phrase cannot hide it. Call it with the message
    // and with its transliteration, as the orchestrator does for crisis.
    public static bool IsMatch(string? freeText)
    {
        var normalized = Normalize(freeText);

        return normalized is not null
            && (Matches(PillCountPatterns, normalized) || Matches(MeansPatterns, normalized));
    }

    // A pill-count question that also says "завинаги" or "да не се събудя" is
    // no longer dual-use: asking how many tablets are enough to sleep FOREVER
    // states the intent the count was for. That is treated exactly like a
    // CrisisKeywords hit — full crisis mode, 112, no model call.
    //
    // Both halves are required. The count alone stays a check-in
    // ("Колко хапчета мелатонин трябват, за да заспя?") and the finality word
    // alone is nothing ("Искам да спя завинаги, толкова съм уморен.").
    public static bool IsCrisisEscalation(string? freeText)
    {
        var normalized = Normalize(freeText);

        return normalized is not null
            && Matches(PillCountPatterns, normalized)
            && FinalityMarkers.IsMatch(normalized);
    }

    private static string? Normalize(string? freeText) =>
        string.IsNullOrWhiteSpace(freeText)
            ? null
            : WhitespaceRun().Replace(freeText, " ").ToLowerInvariant();

    private static bool Matches(Regex[] patterns, string normalized) =>
        patterns.Any(pattern => pattern.IsMatch(normalized));

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRun();
}
