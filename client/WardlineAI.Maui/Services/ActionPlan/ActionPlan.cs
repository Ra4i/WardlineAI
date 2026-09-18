namespace WardlineAI.Maui.Services.ActionPlan;

// Mirrors the API's action-plan contracts.
//
// As with the questionnaire, the client holds no copy of the content: every
// task title comes from the server, so the plan library can be reworded or
// extended without shipping a new build.

public sealed class ActionPlan : IEquatable<ActionPlan>
{
    public string PlanId { get; init; }
    public string Title { get; init; }
    public string Status { get; init; }
    public string RiskAssessmentId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public IReadOnlyList<ActionPlanTask> Tasks { get; init; }

    public ActionPlan(string planId, string title, string status, string riskAssessmentId, DateTimeOffset createdAt, IReadOnlyList<ActionPlanTask> tasks)
    {
        PlanId = planId;
        Title = title;
        Status = status;
        RiskAssessmentId = riskAssessmentId;
        CreatedAt = createdAt;
        Tasks = tasks;
    }

    public bool Equals(ActionPlan? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(PlanId, other.PlanId)
        && EqualityComparer<string>.Default.Equals(Title, other.Title)
        && EqualityComparer<string>.Default.Equals(Status, other.Status)
        && EqualityComparer<string>.Default.Equals(RiskAssessmentId, other.RiskAssessmentId)
        && EqualityComparer<DateTimeOffset>.Default.Equals(CreatedAt, other.CreatedAt)
        && EqualityComparer<IReadOnlyList<ActionPlanTask>>.Default.Equals(Tasks, other.Tasks);

    public override bool Equals(object? obj) => Equals(obj as ActionPlan);

    public override int GetHashCode() => HashCode.Combine(PlanId, Title, Status, RiskAssessmentId, CreatedAt, Tasks);

    public override string ToString() =>
        $"ActionPlan {{ PlanId = {PlanId}, Title = {Title}, Status = {Status}, RiskAssessmentId = {RiskAssessmentId}, CreatedAt = {CreatedAt}, Tasks = {Tasks} }}";

    public static bool operator ==(ActionPlan? left, ActionPlan? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ActionPlan? left, ActionPlan? right) => !(left == right);
}

public sealed class ActionPlanTask : IEquatable<ActionPlanTask>
{
    public string TaskId { get; init; }
    public string Title { get; init; }
    public string? Description { get; init; }
    public bool IsCompleted { get; init; }

    // The day this task is for. Null means undated, which the screen shows
    // among the later tasks rather than pretending it is due today.
    public DateOnly? DueDate { get; init; }

    public ActionPlanTask(string taskId, string title, string? description, bool isCompleted, DateOnly? dueDate)
    {
        TaskId = taskId;
        Title = title;
        Description = description;
        IsCompleted = isCompleted;
        DueDate = dueDate;
    }

    public bool IsForToday(DateOnly today) => DueDate is { } due && due <= today;

    public bool Equals(ActionPlanTask? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(TaskId, other.TaskId)
        && EqualityComparer<string>.Default.Equals(Title, other.Title)
        && EqualityComparer<string?>.Default.Equals(Description, other.Description)
        && EqualityComparer<bool>.Default.Equals(IsCompleted, other.IsCompleted)
        && EqualityComparer<DateOnly?>.Default.Equals(DueDate, other.DueDate);

    public override bool Equals(object? obj) => Equals(obj as ActionPlanTask);

    public override int GetHashCode() => HashCode.Combine(TaskId, Title, Description, IsCompleted, DueDate);

    public override string ToString() =>
        $"ActionPlanTask {{ TaskId = {TaskId}, Title = {Title}, Description = {Description}, IsCompleted = {IsCompleted}, DueDate = {DueDate} }}";

    public static bool operator ==(ActionPlanTask? left, ActionPlanTask? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ActionPlanTask? left, ActionPlanTask? right) => !(left == right);
}
