using System.Diagnostics.CodeAnalysis;

namespace WardlineAI.Api.Entities.RiskAssessment;

// The six dimensions the risk questionnaire measures, straight from the product
// spec. A closed set, never free text: TASK-011's scoring lives in the Python AI
// service and reads these strings out of the stored answers, so a typo here
// would be a silently unscored dimension rather than a compile error.
public enum RiskDimension
{
    SubstanceUseFrequency,
    MentalState,
    FamilyEnvironment,
    SchoolProblems,
    SocialContacts,
    DepressiveSymptoms,
}

// The wire and storage spelling of RiskDimension. One place, so the API
// contract, the column values, the CHECK constraint and what the AI service
// pattern-matches on cannot drift apart.
public static class RiskDimensions
{
    public const string SubstanceUseFrequency = "substance_use_frequency";
    public const string MentalState = "mental_state";
    public const string FamilyEnvironment = "family_environment";
    public const string SchoolProblems = "school_problems";
    public const string SocialContacts = "social_contacts";
    public const string DepressiveSymptoms = "depressive_symptoms";

    public static IReadOnlyList<string> All { get; } =
    [
        SubstanceUseFrequency,
        MentalState,
        FamilyEnvironment,
        SchoolProblems,
        SocialContacts,
        DepressiveSymptoms,
    ];

    public static string ToWire(RiskDimension dimension) => dimension switch
    {
        RiskDimension.SubstanceUseFrequency => SubstanceUseFrequency,
        RiskDimension.MentalState => MentalState,
        RiskDimension.FamilyEnvironment => FamilyEnvironment,
        RiskDimension.SchoolProblems => SchoolProblems,
        RiskDimension.SocialContacts => SocialContacts,
        RiskDimension.DepressiveSymptoms => DepressiveSymptoms,
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, "Unknown risk dimension."),
    };

    // Case-sensitive, like UserModes.TryParse and for the same reason.
    public static bool TryParse(string? value, out RiskDimension dimension)
    {
        switch (value)
        {
            case SubstanceUseFrequency:
                dimension = RiskDimension.SubstanceUseFrequency;
                return true;
            case MentalState:
                dimension = RiskDimension.MentalState;
                return true;
            case FamilyEnvironment:
                dimension = RiskDimension.FamilyEnvironment;
                return true;
            case SchoolProblems:
                dimension = RiskDimension.SchoolProblems;
                return true;
            case SocialContacts:
                dimension = RiskDimension.SocialContacts;
                return true;
            case DepressiveSymptoms:
                dimension = RiskDimension.DepressiveSymptoms;
                return true;
            default:
                dimension = default;
                return false;
        }
    }

    public static RiskDimension Parse(string value) => TryParse(value, out var dimension)
        ? dimension
        : throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown risk dimension.");
}

// What a risk assessment's risk_level can say.
//
// The three real levels are decided by the AI service, whose scoring_config.py
// owns the thresholds. They are spelled here only so the API can recognise and
// store what comes back; nothing in the backend decides what "high" means.
public static class RiskLevels
{
    // Not "low". An unscored assessment has no risk level, and writing a
    // plausible-looking one would be a fabricated clinical judgement — the same
    // rule the dashboards follow about never showing a number nobody measured.
    //
    // An assessment stays at this value when the AI service could not be
    // reached, which is what makes an unscored row visible rather than silently
    // indistinguishable from a low-risk one.
    public const string Pending = "pending";

    public const string Low = "low";
    public const string Moderate = "moderate";
    public const string High = "high";

    // The levels a score may carry. Pending is deliberately not among them:
    // it is the absence of a level, not one of them.
    public static IReadOnlyList<string> Scored { get; } = [Low, Moderate, High];

    // [NotNullWhen] so a caller that has checked a nullable level can pass it
    // straight on: the check is the null check, and repeating it afterwards to
    // satisfy the compiler would read as though it could still be null.
    public static bool IsScoredLevel([NotNullWhen(true)] string? level) =>
        level is not null && Scored.Contains(level, StringComparer.Ordinal);
}
