using System.Text.Json;

namespace WardlineAI.Api.Services.Education;

// One entry of the drug A–Z. Field names and order follow
// Data/Education/substances.json, which is the single source of truth.
public sealed record SubstanceEntry(
    string Slug,
    string Title,
    IReadOnlyList<string> OtherNames,
    string Category,
    string Summary,
    IReadOnlyList<string> Effects,
    IReadOnlyList<string> LongTermEffects,
    string Addiction,
    IReadOnlyList<string> Risks,
    IReadOnlyList<string> DangerousCombinations,
    IReadOnlyList<string> EmergencySigns,
    IReadOnlyList<string> WarningSigns,
    IReadOnlyList<string> HowToHelp,
    string SourceUrl);

// The drug A–Z ("Азбука на наркотиците"): our own summaries of the facts on
// drugsinfo-bg.org, each entry linking back to its page there. Embedded in the
// assembly, so the seeder always has it whatever a deployment copies.
public static class SubstanceCatalog
{
    public const string ResourceName = "WardlineAI.Api.Data.Education.substances.json";

    // The category every entry is filed under in educational_content.
    public const string Category = "Азбука на наркотиците";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static IReadOnlyList<SubstanceEntry> Load()
    {
        using var stream = typeof(SubstanceCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The drug A–Z ({ResourceName}) is not embedded in the API.");

        return JsonSerializer.Deserialize<List<SubstanceEntry>>(stream, SerializerOptions)
            ?? throw new InvalidOperationException("The drug A–Z file is empty.");
    }

    public static string ToJson(SubstanceEntry entry) => JsonSerializer.Serialize(entry, SerializerOptions);
}
