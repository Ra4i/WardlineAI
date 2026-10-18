using System.Text.Json;

namespace WardlineAI.Maui.Services.Education;

// One entry of the drug A–Z, as the body of an educational item of type
// "substance". Field names follow the backend's Data/Education/substances.json;
// a field the body leaves out reads as empty, never null.
public sealed record SubstanceEntry
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public string Slug { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public IReadOnlyList<string> OtherNames { get; init; } = [];
    public string Category { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<string> Effects { get; init; } = [];
    public IReadOnlyList<string> LongTermEffects { get; init; } = [];
    public string Addiction { get; init; } = string.Empty;
    public IReadOnlyList<string> Risks { get; init; } = [];
    public IReadOnlyList<string> DangerousCombinations { get; init; } = [];
    public IReadOnlyList<string> EmergencySigns { get; init; } = [];
    public IReadOnlyList<string> WarningSigns { get; init; } = [];
    public IReadOnlyList<string> HowToHelp { get; init; } = [];
    public string SourceUrl { get; init; } = string.Empty;

    // Null for an item that is not a substance or whose body has no slug or title.
    public static SubstanceEntry? From(EducationItem item)
    {
        if (item.ContentType != EducationContentTypes.Substance || item.Body.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        try
        {
            var entry = item.Body.Deserialize<SubstanceEntry>(SerializerOptions);

            return entry is { Slug.Length: > 0, Title.Length: > 0 } ? entry.WithoutNulls() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // An explicit JSON null overrides the defaults above; put them back.
    private SubstanceEntry WithoutNulls() => this with
    {
        OtherNames = OtherNames ?? [],
        Category = Category ?? string.Empty,
        Summary = Summary ?? string.Empty,
        Effects = Effects ?? [],
        LongTermEffects = LongTermEffects ?? [],
        Addiction = Addiction ?? string.Empty,
        Risks = Risks ?? [],
        DangerousCombinations = DangerousCombinations ?? [],
        EmergencySigns = EmergencySigns ?? [],
        WarningSigns = WarningSigns ?? [],
        HowToHelp = HowToHelp ?? [],
        SourceUrl = SourceUrl ?? string.Empty,
    };
}
