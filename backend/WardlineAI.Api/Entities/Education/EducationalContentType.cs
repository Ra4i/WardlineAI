namespace WardlineAI.Api.Entities.Education;

public enum EducationalContentType
{
    Video,
    Story,
    Simulation,
    Quiz,
    Testimonial,
}

public static class EducationalContentTypes
{
    public const string Video = "video";
    public const string Story = "story";
    public const string Simulation = "simulation";
    public const string Quiz = "quiz";
    public const string Testimonial = "testimonial";

    public static IReadOnlyList<string> All { get; } = [Video, Story, Simulation, Quiz, Testimonial];

    public static string ToWire(EducationalContentType type) => type switch
    {
        EducationalContentType.Video => Video,
        EducationalContentType.Story => Story,
        EducationalContentType.Simulation => Simulation,
        EducationalContentType.Quiz => Quiz,
        EducationalContentType.Testimonial => Testimonial,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown educational content type."),
    };

    public static bool TryParse(string? value, out EducationalContentType type)
    {
        switch (value)
        {
            case Video:
                type = EducationalContentType.Video;
                return true;
            case Story:
                type = EducationalContentType.Story;
                return true;
            case Simulation:
                type = EducationalContentType.Simulation;
                return true;
            case Quiz:
                type = EducationalContentType.Quiz;
                return true;
            case Testimonial:
                type = EducationalContentType.Testimonial;
                return true;
            default:
                type = default;
                return false;
        }
    }

    public static EducationalContentType Parse(string value) => TryParse(value, out var type)
        ? type
        : throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown educational content type.");
}
