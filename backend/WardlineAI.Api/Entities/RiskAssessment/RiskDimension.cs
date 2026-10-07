using System.Diagnostics.CodeAnalysis;

namespace WardlineAI.Api.Entities.RiskAssessment;

public enum RiskDimension
{
    SubstanceUseFrequency,
    MentalState,
    FamilyEnvironment,
    SchoolProblems,
    SocialContacts,
    DepressiveSymptoms,
}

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

public static class RiskLevels
{
    public const string Pending = "pending";

    public const string Low = "low";
    public const string Moderate = "moderate";
    public const string High = "high";

    public static IReadOnlyList<string> Scored { get; } = [Low, Moderate, High];

    public static bool IsScoredLevel([NotNullWhen(true)] string? level) =>
        level is not null && Scored.Contains(level, StringComparer.Ordinal);
}
