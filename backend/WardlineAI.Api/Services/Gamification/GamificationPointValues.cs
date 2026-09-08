namespace WardlineAI.Api.Services.Gamification;

// Every point value this app awards, in one place — TASK-026's own rule:
// values live here, not scattered across the controllers that trigger them.
// Levels (TASK-028) are computed from the total these values accumulate to —
// see GamificationLevels. Missions (TASK-027) award no points of their own;
// see ChallengeCompletionService.
public static class GamificationPointValues
{
    public const int TaskCompleted = 10;
    public const int DiaryEntrySaved = 5;
    public const int AssessmentCompleted = 20;
}
