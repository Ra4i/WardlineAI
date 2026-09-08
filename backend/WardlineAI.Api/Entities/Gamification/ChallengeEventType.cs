namespace WardlineAI.Api.Entities.Gamification;

// Every kind of event a challenge template can name as its completion
// trigger — TASK-027. A closed set: adding a new one means teaching
// ChallengeCompletionService a new case, the same as GamificationConditions'
// count names for badges. A specific challenge never gets its own case; it
// only picks one of these and, for a "do it N times" challenge, a count.
public enum ChallengeEventType
{
    DiaryEntryLogged,
    ActionPlanTaskCompleted,
}

// The wire and storage spelling of ChallengeEventType — the same arrangement
// RiskDimensions uses for RiskDimension, so the column value, the CHECK
// constraint and the API contract cannot drift apart.
public static class ChallengeEventTypes
{
    public const string DiaryEntryLogged = "diary_entry_logged";
    public const string ActionPlanTaskCompleted = "action_plan_task_completed";

    public static IReadOnlyList<string> All { get; } = [DiaryEntryLogged, ActionPlanTaskCompleted];

    public static string ToWire(ChallengeEventType eventType) => eventType switch
    {
        ChallengeEventType.DiaryEntryLogged => DiaryEntryLogged,
        ChallengeEventType.ActionPlanTaskCompleted => ActionPlanTaskCompleted,
        _ => throw new ArgumentOutOfRangeException(nameof(eventType), eventType, "Unknown challenge event type."),
    };

    public static bool TryParse(string? value, out ChallengeEventType eventType)
    {
        switch (value)
        {
            case DiaryEntryLogged:
                eventType = ChallengeEventType.DiaryEntryLogged;
                return true;
            case ActionPlanTaskCompleted:
                eventType = ChallengeEventType.ActionPlanTaskCompleted;
                return true;
            default:
                eventType = default;
                return false;
        }
    }

    public static ChallengeEventType Parse(string value) => TryParse(value, out var eventType)
        ? eventType
        : throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown challenge event type.");
}
