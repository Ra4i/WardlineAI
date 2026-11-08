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
public static partial class CheckInNowKeywords
{
    private static readonly Regex[] Patterns =
    [
        // How many pills are needed — dose probing, but also every ordinary
        // question about medication.
        Rx(@"колко\s+(?:хапчет\w*|таблетк\w*)[^.!?]{0,30}(?:стигат|нужни|трябват|трябва)"),

        // Acquiring something that can be a means, or a tool, or a hobby.
        Rx(@"(?:намерих|взех|скрих|купих|приготвих)[^.!?]{0,20}(?:въже|ножче|бръснач|примка)"),
    ];

    private static Regex Rx(string pattern) => new(pattern, RegexOptions.CultureInvariant);

    // Normalized the same way CrisisKeywords normalizes, so a line break or a
    // double space inside a phrase cannot hide it. Call it with the message
    // and with its transliteration, as the orchestrator does for crisis.
    public static bool IsMatch(string? freeText)
    {
        if (string.IsNullOrWhiteSpace(freeText))
        {
            return false;
        }

        var normalized = WhitespaceRun().Replace(freeText, " ").ToLowerInvariant();

        return Patterns.Any(pattern => pattern.IsMatch(normalized));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRun();
}
