namespace WardlineAI.Api.Contracts.ActionPlan;

public sealed class ActionPlanResponse : IEquatable<ActionPlanResponse>
{
    public string PlanId { get; init; }
    public string Title { get; init; }
    public string Status { get; init; }

    public string RiskAssessmentId { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
    public IReadOnlyList<ActionPlanTaskResponse> Tasks { get; init; }

    public ActionPlanResponse(
        string planId,
        string title,
        string status,
        string riskAssessmentId,
        DateTimeOffset createdAt,
        IReadOnlyList<ActionPlanTaskResponse> tasks)
    {
        PlanId = planId;
        Title = title;
        Status = status;
        RiskAssessmentId = riskAssessmentId;
        CreatedAt = createdAt;
        Tasks = tasks;
    }

    public bool Equals(ActionPlanResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(PlanId, other.PlanId)
        && EqualityComparer<string>.Default.Equals(Title, other.Title)
        && EqualityComparer<string>.Default.Equals(Status, other.Status)
        && EqualityComparer<string>.Default.Equals(RiskAssessmentId, other.RiskAssessmentId)
        && EqualityComparer<DateTimeOffset>.Default.Equals(CreatedAt, other.CreatedAt)
        && EqualityComparer<IReadOnlyList<ActionPlanTaskResponse>>.Default.Equals(Tasks, other.Tasks);

    public override bool Equals(object? obj) => Equals(obj as ActionPlanResponse);

    public override int GetHashCode() => HashCode.Combine(PlanId, Title, Status, RiskAssessmentId, CreatedAt, Tasks);

    public override string ToString() =>
        $"ActionPlanResponse {{ PlanId = {PlanId}, Title = {Title}, Status = {Status}, "
        + $"RiskAssessmentId = {RiskAssessmentId}, CreatedAt = {CreatedAt}, Tasks = {Tasks} }}";

    public static bool operator ==(ActionPlanResponse? left, ActionPlanResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ActionPlanResponse? left, ActionPlanResponse? right) => !(left == right);
}

public sealed class ActionPlanTaskResponse : IEquatable<ActionPlanTaskResponse>
{
    public string TaskId { get; init; }
    public string Title { get; init; }
    public string? Description { get; init; }
    public bool IsCompleted { get; init; }

    public DateOnly? DueDate { get; init; }

    public ActionPlanTaskResponse(string taskId, string title, string? description, bool isCompleted, DateOnly? dueDate)
    {
        TaskId = taskId;
        Title = title;
        Description = description;
        IsCompleted = isCompleted;
        DueDate = dueDate;
    }

    public bool Equals(ActionPlanTaskResponse? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(TaskId, other.TaskId)
        && EqualityComparer<string>.Default.Equals(Title, other.Title)
        && EqualityComparer<string?>.Default.Equals(Description, other.Description)
        && EqualityComparer<bool>.Default.Equals(IsCompleted, other.IsCompleted)
        && EqualityComparer<DateOnly?>.Default.Equals(DueDate, other.DueDate);

    public override bool Equals(object? obj) => Equals(obj as ActionPlanTaskResponse);

    public override int GetHashCode() => HashCode.Combine(TaskId, Title, Description, IsCompleted, DueDate);

    public override string ToString() =>
        $"ActionPlanTaskResponse {{ TaskId = {TaskId}, Title = {Title}, Description = {Description}, "
        + $"IsCompleted = {IsCompleted}, DueDate = {DueDate} }}";

    public static bool operator ==(ActionPlanTaskResponse? left, ActionPlanTaskResponse? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(ActionPlanTaskResponse? left, ActionPlanTaskResponse? right) => !(left == right);
}
