namespace WardlineAI.Api.Entities;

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

// What a risk assessment's risk_level says before TASK-011 has scored it.
public static class RiskLevels
{
    // Not "low". An unscored assessment has no risk level, and writing a
    // plausible-looking one would be a fabricated clinical judgement — the same
    // rule the dashboards follow about never showing a number nobody measured.
    public const string Pending = "pending";
}
