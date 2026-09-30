namespace WardlineAI.Api.Entities.ActionPlan;

public static class ActionPlanStatuses
{
    public const string Active = "active";

    public const string Superseded = "superseded";

    public static IReadOnlyList<string> All { get; } = [Active, Superseded];
}
