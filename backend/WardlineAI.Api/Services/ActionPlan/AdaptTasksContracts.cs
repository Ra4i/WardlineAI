using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.ActionPlan;

// The wire contract with the Python AI service's POST /adapt-tasks.
//
// The division of labour is the same as it is for plan generation: over there
// decides what the next tasks are, this backend decides where they are stored.
// Nothing in this file contains a task title.

public sealed class AdaptTasksRequest : IEquatable<AdaptTasksRequest>
{
    [JsonPropertyName("level")] public string Level { get; init; }
    [JsonPropertyName("mode")] public string Mode { get; init; }

    // The user's recent tasks, oldest first. Only tasks whose day has passed
    // belong here: a plan's unstarted days are not misses, and sending them
    // would read as a fortnight of failure to someone who is simply early.
    [JsonPropertyName("history")] public IReadOnlyList<TaskCompletionRecord> History { get; init; }

    public AdaptTasksRequest(string level, string mode, IReadOnlyList<TaskCompletionRecord> history)
    {
        Level = level;
        Mode = mode;
        History = history;
    }

    public bool Equals(AdaptTasksRequest? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Level, other.Level)
        && EqualityComparer<string>.Default.Equals(Mode, other.Mode)
        && EqualityComparer<IReadOnlyList<TaskCompletionRecord>>.Default.Equals(History, other.History);

    public override bool Equals(object? obj) => Equals(obj as AdaptTasksRequest);

    public override int GetHashCode() => HashCode.Combine(Level, Mode, History);

    public override string ToString() =>
        $"AdaptTasksRequest {{ Level = {Level}, Mode = {Mode}, History = {History} }}";

    public static bool operator ==(AdaptTasksRequest? left, AdaptTasksRequest? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(AdaptTasksRequest? left, AdaptTasksRequest? right) => !(left == right);
}

public sealed class TaskCompletionRecord : IEquatable<TaskCompletionRecord>
{
    [JsonPropertyName("completed")] public bool Completed { get; init; }

    // Null for a row created before adaptation existed. The AI service counts
    // the record toward the completion rate either way — whether someone did
    // the thing is known even when which thing it was has been lost.
    [JsonPropertyName("templateId")] public string? TemplateId { get; init; }
    [JsonPropertyName("tag")] public string? Tag { get; init; }

    public TaskCompletionRecord(bool completed, string? templateId, string? tag)
    {
        Completed = completed;
        TemplateId = templateId;
        Tag = tag;
    }

    public bool Equals(TaskCompletionRecord? other) =>
        other is not null
        && EqualityComparer<bool>.Default.Equals(Completed, other.Completed)
        && EqualityComparer<string?>.Default.Equals(TemplateId, other.TemplateId)
        && EqualityComparer<string?>.Default.Equals(Tag, other.Tag);

    public override bool Equals(object? obj) => Equals(obj as TaskCompletionRecord);

    public override int GetHashCode() => HashCode.Combine(Completed, TemplateId, Tag);

    public override string ToString() =>
        $"TaskCompletionRecord {{ Completed = {Completed}, TemplateId = {TemplateId}, Tag = {Tag} }}";

    public static bool operator ==(TaskCompletionRecord? left, TaskCompletionRecord? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(TaskCompletionRecord? left, TaskCompletionRecord? right) => !(left == right);
}

// The next batch of tasks, as the AI service chose them.
public sealed class AdaptedTasks : IEquatable<AdaptedTasks>
{
    [JsonPropertyName("level")] public string Level { get; init; }
    [JsonPropertyName("mode")] public string Mode { get; init; }

    // Which way the batch moved and the rate that decided it. Neither is stored
    // on a task row; both are logged, so a run that surprised someone can be
    // explained from the logs without re-deriving it.
    [JsonPropertyName("direction")] public string Direction { get; init; }
    [JsonPropertyName("completionRate")] public double? CompletionRate { get; init; }

    [JsonPropertyName("tasks")] public IReadOnlyList<AdaptedTask> Tasks { get; init; }

    public AdaptedTasks(string level, string mode, string direction, double? completionRate, IReadOnlyList<AdaptedTask> tasks)
    {
        Level = level;
        Mode = mode;
        Direction = direction;
        CompletionRate = completionRate;
        Tasks = tasks;
    }

    public bool Equals(AdaptedTasks? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(Level, other.Level)
        && EqualityComparer<string>.Default.Equals(Mode, other.Mode)
        && EqualityComparer<string>.Default.Equals(Direction, other.Direction)
        && EqualityComparer<double?>.Default.Equals(CompletionRate, other.CompletionRate)
        && EqualityComparer<IReadOnlyList<AdaptedTask>>.Default.Equals(Tasks, other.Tasks);

    public override bool Equals(object? obj) => Equals(obj as AdaptedTasks);

    public override int GetHashCode() => HashCode.Combine(Level, Mode, Direction, CompletionRate, Tasks);

    public override string ToString() =>
        $"AdaptedTasks {{ Level = {Level}, Mode = {Mode}, Direction = {Direction}, "
        + $"CompletionRate = {CompletionRate}, Tasks = {Tasks} }}";

    public static bool operator ==(AdaptedTasks? left, AdaptedTasks? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(AdaptedTasks? left, AdaptedTasks? right) => !(left == right);
}

public sealed class AdaptedTask : IEquatable<AdaptedTask>
{
    [JsonPropertyName("templateId")] public string TemplateId { get; init; }
    [JsonPropertyName("title")] public string Title { get; init; }
    [JsonPropertyName("description")] public string Description { get; init; }
    [JsonPropertyName("tag")] public string Tag { get; init; }
    [JsonPropertyName("dimension")] public string? Dimension { get; init; }

    // How much the task asks of someone, on the AI service's own scale. Stored
    // nowhere: the backend forwards history and stores titles, and what the
    // scale means is not something this side should start having opinions about.
    [JsonPropertyName("effort")] public int Effort { get; init; }

    // Days from the day the batch is applied; 0 is that day.
    [JsonPropertyName("dayOffset")] public int DayOffset { get; init; }

    // True when the user has had this task before, which a reinforcing batch is
    // supposed to produce. Carried so the screen can tell a repeat from
    // something new rather than guess.
    [JsonPropertyName("repeated")] public bool Repeated { get; init; }

    public AdaptedTask(
        string templateId,
        string title,
        string description,
        string tag,
        string? dimension,
        int effort,
        int dayOffset,
        bool repeated)
    {
        TemplateId = templateId;
        Title = title;
        Description = description;
        Tag = tag;
        Dimension = dimension;
        Effort = effort;
        DayOffset = dayOffset;
        Repeated = repeated;
    }

    public bool Equals(AdaptedTask? other) =>
        other is not null
        && EqualityComparer<string>.Default.Equals(TemplateId, other.TemplateId)
        && EqualityComparer<string>.Default.Equals(Title, other.Title)
        && EqualityComparer<string>.Default.Equals(Description, other.Description)
        && EqualityComparer<string>.Default.Equals(Tag, other.Tag)
        && EqualityComparer<string?>.Default.Equals(Dimension, other.Dimension)
        && EqualityComparer<int>.Default.Equals(Effort, other.Effort)
        && EqualityComparer<int>.Default.Equals(DayOffset, other.DayOffset)
        && EqualityComparer<bool>.Default.Equals(Repeated, other.Repeated);

    public override bool Equals(object? obj) => Equals(obj as AdaptedTask);

    public override int GetHashCode() => HashCode.Combine(TemplateId, Title, Description, Tag, Dimension, Effort, DayOffset, Repeated);

    public override string ToString() =>
        $"AdaptedTask {{ TemplateId = {TemplateId}, Title = {Title}, Description = {Description}, Tag = {Tag}, "
        + $"Dimension = {Dimension}, Effort = {Effort}, DayOffset = {DayOffset}, Repeated = {Repeated} }}";

    public static bool operator ==(AdaptedTask? left, AdaptedTask? right) =>
        ReferenceEquals(left, right) || (left is not null && left.Equals(right));

    public static bool operator !=(AdaptedTask? left, AdaptedTask? right) => !(left == right);
}
