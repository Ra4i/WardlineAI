namespace WardlineAI.Api.Entities.ActionPlan;

// What an action plan's status column can say.
public static class ActionPlanStatuses
{
    // The plan the user is working through. One per user at a time: generating
    // a new plan supersedes the last, rather than leaving two "current" plans
    // and no rule for which one GET /action-plans/current means.
    public const string Active = "active";

    // Replaced by a newer plan. Kept rather than deleted: the tasks under it
    // are a record of what someone was asked to do and what they completed,
    // which TASK-013 reads and which nobody should silently erase.
    public const string Superseded = "superseded";

    public static IReadOnlyList<string> All { get; } = [Active, Superseded];
}
