using System.Text.Json;

namespace WardlineAI.Maui.Services.Education;

// One question from a quiz item's body — the backend's
// {"questions":[{"prompt":...,"options":[...],"correctIndex":...}]} shape.
public sealed record EducationQuizQuestion(string Prompt, IReadOnlyList<string> Options, int CorrectIndex)
{
    // Reads every question straight out of the raw body a quiz item carries —
    // the one place that shape is parsed, so a viewer never touches
    // JsonElement itself. A question missing a field it needs is skipped
    // rather than a reason to fail the whole quiz — the same "one bad row
    // does not break the rest" rule GamificationConditions follows for a
    // badge condition it does not recognise.
    public static IReadOnlyList<EducationQuizQuestion> ParseAll(JsonElement body)
    {
        if (!body.TryGetProperty("questions", out var questions) || questions.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<EducationQuizQuestion>();

        foreach (var question in questions.EnumerateArray())
        {
            if (question.ValueKind != JsonValueKind.Object
                || !question.TryGetProperty("prompt", out var prompt)
                || !question.TryGetProperty("options", out var options)
                || options.ValueKind != JsonValueKind.Array
                || !question.TryGetProperty("correctIndex", out var correctIndex)
                || !correctIndex.TryGetInt32(out var correctIndexValue))
            {
                continue;
            }

            result.Add(new EducationQuizQuestion(
                prompt.GetString() ?? string.Empty,
                [.. options.EnumerateArray().Select(option => option.GetString() ?? string.Empty)],
                correctIndexValue));
        }

        return result;
    }
}
