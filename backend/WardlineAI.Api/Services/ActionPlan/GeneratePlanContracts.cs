using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.ActionPlan;

// The wire contract with the Python AI service's POST /generate-plan.

public sealed class GeneratePlanRequest : IEquatable<GeneratePlanRequest>
{
    [JsonPropertyName("level")] public string Level { get; init; }
    [JsonPropertyName("mode")] public string Mode { get; init; }

    // The breakdown from POST /score-risk, forwarded whole. It is what makes
    // two plans at the same level differ according to what each person
    // actually reported, so it is recomputed at generation time rather than
    // being left out.
    [JsonPropertyName("breakdown")] public IReadOnlyDictionary<string, RiskScoreDimension> Breakdown { get; init; }

    public GeneratePlanRequest(string level, string mode, IReadOnlyDictionary<string, RiskScoreDimension> breakdown)
    {
        Level = level;
        Mode = mode;
        Breakdown = breakdown;
    }

    public bool Equals(GeneratePlanRequest? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Level, other.Level)
        && EqualityComparer<string>.Default.Equals(Mode, other.Mode)
        && EqualityComparer<IReadOnlyDictionary<string, RiskScoreDimension>>.Default.Equals(Breakdown, other.Breakdown);

    public override bool Equals(object? obj) => Equals(obj as GeneratePlanRequest);

    public override int GetHashCode() => HashCode.Combine(Level, Mode, Breakdown);

    public override string ToString() =>
        $"GeneratePlanRequest {{ Level = {Level}, Mode = {Mode}, Breakdown = {Breakdown} }}";

    public static bool operator ==(GeneratePlanRequest? left, GeneratePlanRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(GeneratePlanRequest? left, GeneratePlanRequest? right) => !(left == right);
}

// The plan as the AI service produces it. The backend stores this document
// whole on action_plans.structure and also fans its tasks out into individual
// action_plan_tasks rows — the rows are what TASK-013 tracks and adapts; the
// document is the record of what was generated and why.
public sealed class GeneratedPlan : IEquatable<GeneratedPlan>
{
    [JsonPropertyName("title")] public string Title { get; init; }
    [JsonPropertyName("level")] public string Level { get; init; }
    [JsonPropertyName("mode")] public string Mode { get; init; }
    [JsonPropertyName("days")] public int Days { get; init; }
    [JsonPropertyName("tasks")] public IReadOnlyList<GeneratedPlanTask> Tasks { get; init; }

    public GeneratedPlan(string title, string level, string mode, int days, IReadOnlyList<GeneratedPlanTask> tasks)
    {
        Title = title;
        Level = level;
        Mode = mode;
        Days = days;
        Tasks = tasks;
    }

    public bool Equals(GeneratedPlan? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Title, other.Title)
        && EqualityComparer<string>.Default.Equals(Level, other.Level)
        && EqualityComparer<string>.Default.Equals(Mode, other.Mode)
        && EqualityComparer<int>.Default.Equals(Days, other.Days)
        && EqualityComparer<IReadOnlyList<GeneratedPlanTask>>.Default.Equals(Tasks, other.Tasks);

    public override bool Equals(object? obj) => Equals(obj as GeneratedPlan);

    public override int GetHashCode() => HashCode.Combine(Title, Level, Mode, Days, Tasks);

    public override string ToString() =>
        $"GeneratedPlan {{ Title = {Title}, Level = {Level}, Mode = {Mode}, Days = {Days}, Tasks = {Tasks} }}";

    public static bool operator ==(GeneratedPlan? left, GeneratedPlan? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(GeneratedPlan? left, GeneratedPlan? right) => !(left == right);
}

public sealed class GeneratedPlanTask : IEquatable<GeneratedPlanTask>
{
    [JsonPropertyName("templateId")] public string TemplateId { get; init; }
    [JsonPropertyName("title")] public string Title { get; init; }
    [JsonPropertyName("description")] public string Description { get; init; }
    [JsonPropertyName("tag")] public string Tag { get; init; }
    [JsonPropertyName("dimension")] public string? Dimension { get; init; }

    // Days from the start of the plan; 0 is today.
    [JsonPropertyName("dayOffset")] public int DayOffset { get; init; }

    public GeneratedPlanTask(string templateId, string title, string description, string tag, string? dimension, int dayOffset)
    {
        TemplateId = templateId;
        Title = title;
        Description = description;
        Tag = tag;
        Dimension = dimension;
        DayOffset = dayOffset;
    }

    public bool Equals(GeneratedPlanTask? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(TemplateId, other.TemplateId)
        && EqualityComparer<string>.Default.Equals(Title, other.Title)
        && EqualityComparer<string>.Default.Equals(Description, other.Description)
        && EqualityComparer<string>.Default.Equals(Tag, other.Tag)
        && EqualityComparer<string?>.Default.Equals(Dimension, other.Dimension)
        && EqualityComparer<int>.Default.Equals(DayOffset, other.DayOffset);

    public override bool Equals(object? obj) => Equals(obj as GeneratedPlanTask);

    public override int GetHashCode() => HashCode.Combine(TemplateId, Title, Description, Tag, Dimension, DayOffset);

    public override string ToString() =>
        $"GeneratedPlanTask {{ TemplateId = {TemplateId}, Title = {Title}, Description = {Description}, "
        + $"Tag = {Tag}, Dimension = {Dimension}, DayOffset = {DayOffset} }}";

    public static bool operator ==(GeneratedPlanTask? left, GeneratedPlanTask? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(GeneratedPlanTask? left, GeneratedPlanTask? right) => !(left == right);
}
