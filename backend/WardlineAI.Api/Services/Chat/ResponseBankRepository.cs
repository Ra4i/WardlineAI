using System.Text.Json;
using WardlineAI.Api.Entities.Profile;

namespace WardlineAI.Api.Services.Chat;

public sealed class ResponseBankRepository
{
    public const string PsychologistPersona = "psychologist";
    public const string ParentPersona = "parent";

    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>> _banks;

    public ResponseBankRepository(IHostEnvironment environment)
    {
        var directory = Path.Combine(environment.ContentRootPath, "Data", "DialogueResponses");

        _banks = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>
        {
            [PsychologistPersona] = LoadBank(Path.Combine(directory, "psychologist.json")),
            [ParentPersona] = LoadBank(Path.Combine(directory, "parent.json")),
        };
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> ForMode(UserMode? mode) => mode switch
    {
        UserMode.Parent => _banks[ParentPersona],
        _ => _banks[PsychologistPersona],
    };

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> LoadBank(string path)
    {
        if (!File.Exists(path))
        {
            throw new InvalidOperationException(
                $"No dialogue response bank at '{path}'. The dialogue engine cannot start without it.");
        }

        var json = File.ReadAllText(path);

        var parsed = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)
            ?? throw new InvalidOperationException($"The dialogue response bank at '{path}' is empty or malformed.");

        var bank = parsed
            .Where(entry => entry.Value.ValueKind == JsonValueKind.Array)
            .ToDictionary(
                entry => entry.Key,
                IReadOnlyList<string> (entry) => entry.Value.EnumerateArray().Select(v => v.GetString()!).ToArray(),
                StringComparer.Ordinal);

        var missing = EmotionTags.All
            .Where(tag => !bank.TryGetValue(tag, out var variants) || variants.Count == 0)
            .ToList();

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"The dialogue response bank at '{path}' is missing at least one reply variant for: "
                + string.Join(", ", missing) + ".");
        }

        return bank;
    }
}
