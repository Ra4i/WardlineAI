using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using WardlineAI.Api.Contracts.Admin;
using WardlineAI.Api.Entities.Education;
using WardlineAI.Api.Entities.Profile;
using WardlineAI.Api.Errors;

namespace WardlineAI.Api.Services.Education;

// What the admin API accepted, already normalized: the body here is canonical
// JSON produced by re-serializing a typed DTO, not the bytes the request
// carried.
public sealed record ValidatedEducation(
    string Title,
    string? Slug,
    EducationalContentType ContentType,
    string Body,
    IReadOnlyList<string> TargetModes,
    string? Category,
    int DisplayOrder,
    bool IsPublished);

// The one gate in front of educational_content. Everything it rejects, it
// rejects with a ValidationException whose message names the field and the
// rule, because the only caller is a form that has to show it to a person.
public static class AdminEducationValidator
{
    private static readonly JsonSerializerOptions BodyOptions = new(JsonSerializerDefaults.Web)
    {
        // The reason unknown fields are an error rather than something ignored:
        // a typo'd key would otherwise be stored, returned to the client, and
        // silently do nothing on the screen.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    // Slugs are in a unique index shared with the drug A–Z, and
    // SubstanceContentSeeder throws on a clash -- which happens at startup,
    // after migrations, where it would stop the API from starting. So a slug
    // the catalog owns is refused here, at the only point where a person can
    // still be told why.
    private static readonly Lazy<HashSet<string>> CatalogSlugs = new(() =>
        SubstanceCatalog.Load().Select(entry => entry.Slug).ToHashSet(StringComparer.Ordinal));

    public static ValidatedEducation Validate(AdminEducationRequest? request)
    {
        if (request is null)
        {
            throw new ValidationException("A body is required.");
        }

        var contentType = ParseContentType(request.ContentType);

        var title = Required(request.Title, "title", EducationBodyLimits.MaxTitle);
        var slug = ValidateSlug(request.Slug);
        var category = Optional(request.Category, "category", EducationBodyLimits.MaxCategory);
        var modes = ValidateModes(request.TargetModes);
        var order = ValidateDisplayOrder(request.DisplayOrder);

        var body = ValidateBody(contentType, request.Body);

        return new ValidatedEducation(
            title,
            slug,
            contentType,
            body,
            modes,
            category,
            order,
            request.IsPublished ?? false);
    }

    // The five authored types. substance is a real content type and the admin
    // API lists and shows it, but it cannot be written here: those rows are
    // rewritten from substances.json on every startup, so an edit would last
    // until the next restart and a creation would be deleted outright.
    public static IReadOnlyList<string> Writable { get; } =
    [
        EducationalContentTypes.Video,
        EducationalContentTypes.Story,
        EducationalContentTypes.Simulation,
        EducationalContentTypes.Quiz,
        EducationalContentTypes.Testimonial,
    ];

    public static bool IsWritable(EducationalContentType type) =>
        type is not EducationalContentType.Substance;

    private static EducationalContentType ParseContentType(string? value)
    {
        if (!EducationalContentTypes.TryParse(value, out var contentType))
        {
            throw new ValidationException(
                $"contentType must be one of {string.Join(", ", Writable)}.");
        }

        if (!IsWritable(contentType))
        {
            throw new ValidationException(
                $"contentType '{EducationalContentTypes.Substance}' cannot be managed here: the drug A–Z is "
                + "rewritten from the bundled substances.json every time the API starts, so a change "
                + "made here would be reverted. Edit that file and redeploy instead.");
        }

        return contentType;
    }

    private static string ValidateBody(EducationalContentType contentType, JsonElement body)
    {
        if (body.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            throw new ValidationException("body is required.");
        }

        if (body.ValueKind != JsonValueKind.Object)
        {
            throw new ValidationException("body must be a JSON object.");
        }

        var canonical = contentType switch
        {
            EducationalContentType.Video => Canonical(Video(Read<VideoBody>(body))),
            EducationalContentType.Story => Canonical(Story(Read<StoryBody>(body))),
            EducationalContentType.Simulation => Canonical(Simulation(Read<SimulationBody>(body))),
            EducationalContentType.Quiz => Canonical(Quiz(Read<QuizBody>(body))),
            EducationalContentType.Testimonial => Canonical(Testimonial(Read<TestimonialBody>(body))),
            _ => throw new ValidationException("contentType cannot be managed here."),
        };

        if (Encoding.UTF8.GetByteCount(canonical) > EducationBodyLimits.MaxBodyBytes)
        {
            throw new ValidationException(
                $"body must be at most {EducationBodyLimits.MaxBodyBytes} bytes.");
        }

        return canonical;
    }

    private static T Read<T>(JsonElement body)
    {
        try
        {
            return body.Deserialize<T>(BodyOptions)
                ?? throw new ValidationException("body is required.");
        }
        catch (JsonException exception)
        {
            // The serializer's message names the offending member for an
            // unmapped field and the path for a type mismatch, which is exactly
            // what the form needs to show. It carries no values from elsewhere.
            throw new ValidationException($"body is not valid for this content type: {exception.Message}");
        }
    }

    private static string Canonical<T>(T body) => JsonSerializer.Serialize(body, BodyOptions);

    private static VideoBody Video(VideoBody body)
    {
        var url = Required(body.Url, "body.url", EducationBodyLimits.MaxUrl);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed))
        {
            throw new ValidationException("body.url must be an absolute URL.");
        }

        // https only: the Android client ships with cleartext traffic off, so an
        // http URL would be stored, listed, and then fail to play on the device.
        if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
        {
            throw new ValidationException("body.url must use https.");
        }

        if (body.DurationSeconds is < 1 or > EducationBodyLimits.MaxDurationSeconds)
        {
            throw new ValidationException(
                $"body.durationSeconds must be between 1 and {EducationBodyLimits.MaxDurationSeconds}.");
        }

        return new VideoBody(url, body.DurationSeconds);
    }

    private static StoryBody Story(StoryBody body)
    {
        var paragraphs = Collection(
            body.Paragraphs, "body.paragraphs", 1, EducationBodyLimits.MaxParagraphs);

        return new StoryBody(
        [
            .. paragraphs.Select((paragraph, index) =>
                Required(paragraph, $"body.paragraphs[{index}]", EducationBodyLimits.MaxParagraph)),
        ]);
    }

    private static SimulationBody Simulation(SimulationBody body)
    {
        var steps = Collection(body.Steps, "body.steps", 1, EducationBodyLimits.MaxSteps);

        return new SimulationBody(
        [
            .. steps.Select((step, index) => new SimulationStep(
                Required(step?.Prompt, $"body.steps[{index}].prompt", EducationBodyLimits.MaxPrompt),
                Choices(step?.Choices, $"body.steps[{index}].choices"))),
        ]);
    }

    private static QuizBody Quiz(QuizBody body)
    {
        var questions = Collection(body.Questions, "body.questions", 1, EducationBodyLimits.MaxQuestions);

        return new QuizBody(
        [
            .. questions.Select((question, index) =>
            {
                var options = Choices(question?.Options, $"body.questions[{index}].options");
                var correct = question?.CorrectIndex ?? 0;

                if (correct < 0 || correct >= options.Count)
                {
                    throw new ValidationException(
                        $"body.questions[{index}].correctIndex must point at one of its options "
                        + $"(0 to {options.Count - 1}).");
                }

                return new QuizQuestion(
                    Required(question?.Prompt, $"body.questions[{index}].prompt", EducationBodyLimits.MaxPrompt),
                    options,
                    correct);
            }),
        ]);
    }

    private static TestimonialBody Testimonial(TestimonialBody body) =>
        new(
            Required(body.Quote, "body.quote", EducationBodyLimits.MaxQuote),
            Required(body.Author, "body.author", EducationBodyLimits.MaxAuthor));

    private static IReadOnlyList<string> Choices(IReadOnlyList<string>? choices, string field)
    {
        var present = Collection(
            choices, field, EducationBodyLimits.MinChoices, EducationBodyLimits.MaxChoices);

        return
        [
            .. present.Select((choice, index) =>
                Required(choice, $"{field}[{index}]", EducationBodyLimits.MaxChoice)),
        ];
    }

    private static IReadOnlyList<T> Collection<T>(
        IReadOnlyList<T>? values, string field, int minimum, int maximum)
    {
        if (values is null || values.Count < minimum)
        {
            throw new ValidationException($"{field} must have at least {minimum} item(s).");
        }

        if (values.Count > maximum)
        {
            throw new ValidationException($"{field} must have at most {maximum} item(s).");
        }

        return values;
    }

    private static string Required(string? value, string field, int maximum)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ValidationException($"{field} is required.");
        }

        var trimmed = value.Trim();

        if (trimmed.Length > maximum)
        {
            throw new ValidationException($"{field} must be at most {maximum} characters.");
        }

        return trimmed;
    }

    private static string? Optional(string? value, string field, int maximum)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();

        if (trimmed.Length > maximum)
        {
            throw new ValidationException($"{field} must be at most {maximum} characters.");
        }

        return trimmed;
    }

    private static string? ValidateSlug(string? value)
    {
        var slug = Optional(value, "slug", EducationBodyLimits.MaxSlug);

        if (slug is null)
        {
            return null;
        }

        if (!slug.All(character =>
                character is >= 'a' and <= 'z' || character is >= '0' and <= '9' || character is '-'))
        {
            throw new ValidationException(
                "slug may contain only lowercase letters a-z, digits and hyphens.");
        }

        if (CatalogSlugs.Value.Contains(slug))
        {
            throw new ValidationException(
                $"slug '{slug}' belongs to the drug A–Z and cannot be reused: the slug index is shared, "
                + "and the startup seeder refuses to start the API if another item has taken one of its "
                + "slugs. Pick a different slug.");
        }

        return slug;
    }

    private static IReadOnlyList<string> ValidateModes(IReadOnlyList<string>? modes)
    {
        // Empty means every mode, which is how the seeded quiz is authored.
        if (modes is null || modes.Count == 0)
        {
            return [];
        }

        foreach (var mode in modes)
        {
            if (!UserModes.TryParse(mode, out _))
            {
                throw new ValidationException(
                    $"targetModes must each be one of {string.Join(", ", UserModes.All)}.");
            }
        }

        var distinct = modes.Distinct(StringComparer.Ordinal).ToList();

        if (distinct.Count != modes.Count)
        {
            throw new ValidationException("targetModes must not repeat a mode.");
        }

        return distinct;
    }

    private static int ValidateDisplayOrder(int? order)
    {
        var value = order ?? 0;

        if (value is < 0 or > EducationBodyLimits.MaxDisplayOrder)
        {
            throw new ValidationException(
                $"displayOrder must be between 0 and {EducationBodyLimits.MaxDisplayOrder}.");
        }

        return value;
    }
}
