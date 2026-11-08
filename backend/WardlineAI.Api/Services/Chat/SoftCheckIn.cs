namespace WardlineAI.Api.Services.Chat;

// The soft crisis tier's one gentle line, appended to the reply in code.
//
// Asking the model for it did not work. Tried twice as a prompt instruction —
// in the system prompt and appended after the history — BgGPT 4B followed
// neither: over three soft turns through the real hub one asked a real
// follow-up, one answered about itself, one ignored it, and the in-app
// resources button was named in none of them. Appended after the history the
// instruction also broke the replies. So this follows CrisisSafety: the text
// that must appear is written here, reviewed here, and added in code.
//
// The wording is deliberately low-key. The soft tier fires on ordinary
// messages by design — most benign messages land in it — so a wrong hit has to
// cost nothing more than a question someone can ignore. No 112 and no
// emergency framing: those belong to the full tier and to CrisisKeywords.
public static class SoftCheckIn
{
    // The variant that names the crisis-resources button. Kept addressable
    // because some hits should always point at it rather than just ask how
    // someone is.
    public const int ResourcesVariant = 2;

    public static readonly IReadOnlyList<string> BulgarianLines =
    [
        "Между другото, как си всъщност днес?",
        "А ти как се чувстваш напоследък? Ако нещо те натоварва, можеш да ми кажеш.",
        // Matches the client's own button label (ChatLabels.CrisisAction).
        "Ако някога ти стане тежко, бутонът „Виж кризисни ресурси“ горе винаги е на разположение.",
    ];

    public static readonly IReadOnlyList<string> EnglishLines =
    [
        "By the way, how are you really doing today?",
        "And how have you been feeling lately? If something is weighing on you, you can tell me.",
        "If things ever get heavy, the “See crisis resources” button at the top is always there.",
    ];

    // Same split as HarmInfoSafety reads from HarmInfoKeywords: Bulgarian or
    // English, nothing else. Decided on the detection text, which is already
    // transliterated (ChatTurnOrchestrator), so Latin-script Bulgarian —
    // "kak si" — counts as Bulgarian rather than English.
    public static string LanguageOf(string? detectionText) =>
        detectionText is not null && detectionText.Any(IsCyrillic)
            ? HarmInfoKeywords.Bulgarian
            : HarmInfoKeywords.English;

    public static IReadOnlyList<string> LinesFor(string language) =>
        language == HarmInfoKeywords.English ? EnglishLines : BulgarianLines;

    public static string LineFor(string language, int variant)
    {
        var lines = LinesFor(language);

        return lines[Math.Clamp(variant, 0, lines.Count - 1)];
    }

    // Appended the same way CrisisSafety appends its pointer: a blank line
    // between the reply and the line, and never on an empty reply — a turn
    // whose reply never arrived gets the client's error card, not a question.
    public static string Append(string reply, string? line) =>
        string.IsNullOrEmpty(line) || string.IsNullOrWhiteSpace(reply)
            ? reply
            : $"{reply}\n\n{line}";

    private static bool IsCyrillic(char character) => character is >= 'Ѐ' and <= 'ӿ';

    public static bool ContainsLine(string? reply) =>
        reply is not null
        && BulgarianLines.Concat(EnglishLines)
            .Any(line => reply.EndsWith(line, StringComparison.Ordinal));
}
