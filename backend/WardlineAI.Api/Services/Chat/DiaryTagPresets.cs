using System.Text.RegularExpressions;

namespace WardlineAI.Api.Services.Chat;

// The diary's preset tags, mirrored from the client (DiaryLabels.TriggerPresets
// and HelpedPresets; DiaryTagPresetsDriftTests keeps the copies equal).
//
// A diary tag is either one of these chips or something the person typed, and
// a typed tag is free text. The chat context only ever carries presets, so
// nothing a person wrote in their own words reaches the model.
public static partial class DiaryTagPresets
{
    private static readonly string[] TriggerList =
        ["стрес", "самота", "скука", "компания", "конфликт", "умора", "пари", "тъга"];

    private static readonly string[] HelpedList =
        ["разходка", "разговор", "спорт", "музика", "сън", "близък човек", "зает с нещо"];

    public static IReadOnlyList<string> Triggers => TriggerList;

    public static IReadOnlyList<string> Helped => HelpedList;

    // The preset's own spelling for a tag, or null when the tag is not a preset.
    public static string? TriggerPreset(string tag) =>
        TriggerList.FirstOrDefault(preset => string.Equals(preset, tag.Trim(), StringComparison.OrdinalIgnoreCase));

    // Where a trigger preset sits in the client's chip order; ties rank by it.
    public static int TriggerRank(string preset) => Array.IndexOf(TriggerList, preset);

    // DiaryInsightsAnalyzer quotes the tag an insight is about as «tag». An
    // insight is safe to pass on only when every tag it quotes is a preset.
    public static bool QuotesOnlyPresets(string statement) =>
        QuotedTag().Matches(statement).All(match => IsPreset(match.Groups[1].Value));

    private static bool IsPreset(string tag) =>
        TriggerList.Concat(HelpedList).Any(preset => string.Equals(preset, tag.Trim(), StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex("«([^»]*)»")]
    private static partial Regex QuotedTag();
}
