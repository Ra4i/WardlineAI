using System.Text.Json;
using WardlineAI.Api.Entities.Profile;

namespace WardlineAI.Api.Services.Chat;

// The curated, hand-authored reply banks the dialogue engine (see
// DialogueEngineService) selects from — one per persona, keyed by TASK-034's
// emotion tag. Loaded once at startup, the same "fail loudly on bad data
// rather than serve nonsense" philosophy ai-service's EmotionClassifier
// holds to for its own model artifact: a bank missing a tag, or with an
// empty variant list for one, crashes the process immediately rather than
// silently falling back to neutral for every person the classifier tags
// anything else.
//
// Deliberately loaded from a plain JSON file on disk (see
// Data/DialogueResponses/*.json) rather than compiled into this assembly as
// a C# literal: editing tone or wording is then a content change — edit the
// file and restart the process — rather than a recompile and a full
// redeploy. Loaded once here, not re-read per request or watched for
// changes; a true hot reload was judged more machinery than this feature
// needs.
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

    // Friend mode reuses the psychologist bank rather than getting its
    // own — the same fallback ChatSystemPrompts' retired LLM system prompt
    // used to document: TASK-020 only ever added a parent persona, and
    // nothing in the brief asks for a friend-specific tone distinct from
    // the psychologist's warm, non-judgemental one. An unset mode falls
    // back the same way.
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

        // Every array-valued entry is an emotion tag's variants. Anything
        // else (a top-level "_comment" string, say — JSON has no native
        // comment syntax, and a bank is exactly the kind of file someone
        // editing tone by hand benefits from being able to annotate) is
        // skipped rather than rejected.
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
