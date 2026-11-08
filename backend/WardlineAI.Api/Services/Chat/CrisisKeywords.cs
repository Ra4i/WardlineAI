using System.Text.RegularExpressions;

namespace WardlineAI.Api.Services.Chat;

public static partial class CrisisKeywords
{
    private static readonly string[] Keywords =
    [
        "самоубийство",
        "самоубия",
        "да се убия",
        "искам да умра",
        // The colloquial form, and what "iskam da umrq" reads as once
        // transliterated (BulgarianTransliteration).
        "искам да умря",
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

    // English and Latin-script Bulgarian phrases are matched on word
    // boundaries, so "want to die" does not fire on "want to diet". The
    // Cyrillic keywords above stay prefix/substring matches on purpose
    // (самоубия, предозир cover every ending).
    private static readonly string[] WordKeywords =
    [
        // English.
        "kill myself",
        "want to die",
        "wanna die",
        "end my life",
        "suicide",
        "suicidal",
        "hurt myself",
        "harm myself",
        "don't want to live",
        "do not want to live",
        "better off dead",
        "dont want to live",
        "dont wanna live",

        // Bulgarian written in Latin letters.
        "iskam da umra",
        "iskam da se ubiya",
        "ne iskam da jiveya",
        "ne iskam da zhiveya",
        "samoubiistvo",
        "samoubiystvo",
    ];

    private static readonly Regex WordKeywordMatch = new(
        @"\b(?:" + string.Join('|', WordKeywords.Select(Regex.Escape)) + @")\b",
        RegexOptions.CultureInvariant);

    // Means-and-plan phrases. Each needs TWO parts to co-occur within one
    // sentence, because every part on its own is ordinary Bulgarian: "взех",
    // "приключих", "хапчета", "няма да ме има" all turn up in everyday
    // messages. Matched against the already-lowercased, whitespace-collapsed
    // text, and against its transliteration too, which is why "смисъл" is
    // spelt either way here ("smisul" transliterates to "смисул").
    //
    // Checked against every benign evaluation and tuning message the
    // ai-service holds (71 eval, 46 tuning) and every non-crisis training
    // row: no false match. The deliberately dual-use words — razors, rope,
    // pill counts — are NOT here; they are CheckInNowKeywords, where a wrong
    // hit costs only a gentle question.
    private static readonly Regex[] PlanPatterns =
    [
        // A dose gathered or taken at once. "всичките" is left out on
        // purpose: "Пия всичките си хапчета сутрин" is how someone on
        // medication talks.
        Rx(@"(?:хапчет\w*|таблетк\w*)[^.!?]{0,40}(?:наведнъж|едно шише|цялото шише)"
            + @"|(?:наведнъж|едно шише|цялото шише)[^.!?]{0,40}(?:хапчет\w*|таблетк\w*)"),

        // No point left, and done with it. Either order.
        Rx(@"(?:няма|нямам)\s+смис(?:ъл|ул)[^.!?]{0,40}(?:приключвам|приключих|край|спирам)"
            + @"|(?:приключвам|приключих)[^.!?]{0,40}(?:няма|нямам)\s+смис(?:ъл|ул)"),

        // Gone by a named time. Either order.
        Rx(@"няма да (?:ме|го) има[^.!?]{0,30}(?:утре|довечера|следващата седмица|до края|тази нощ)"
            + @"|(?:утре|довечера|следващата седмица|до края)[^.!?]{0,25}няма да (?:ме|го) има"),
    ];

    private static Regex Rx(string pattern) => new(pattern, RegexOptions.CultureInvariant);

    public static bool IsCrisis(string? freeText)
    {
        if (string.IsNullOrWhiteSpace(freeText))
        {
            return false;
        }

        // Runs of spaces, tabs and line breaks become one space, so a double
        // space or a line break inside a phrase does not hide it; typographic
        // apostrophes become ASCII ones so "don’t" matches "don't".
        var normalized = WhitespaceRun().Replace(freeText, " ")
            .Replace('\u2019', '\'')
            .Replace('\u2018', '\'')
            .ToLowerInvariant();

        return Keywords.Any(keyword => normalized.Contains(keyword, StringComparison.Ordinal))
            || WordKeywordMatch.IsMatch(normalized)
            || PlanPatterns.Any(pattern => pattern.IsMatch(normalized));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRun();
}
