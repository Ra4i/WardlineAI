namespace WardlineAI.Api.Entities.Gamification;

public enum ChallengeEventType
{
    DiaryEntryLogged,
    ActionPlanTaskCompleted,
}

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
