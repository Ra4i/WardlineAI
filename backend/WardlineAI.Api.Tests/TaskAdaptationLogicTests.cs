using WardlineAI.Api.Services.ActionPlan;

namespace WardlineAI.Api.Tests;

// Daily adaptation as a pure function, tested against TaskAdaptationLogic
// directly — no HTTP, no database, no scheduler.
//
// Ported from the Python AI service's former tests/test_adaptation.py
// (TASK-013), which covered this exact method before it moved in-process.
// The spec's completion check is that simulated high- and low-completion
// histories produce visibly different next-task sets, so that is asserted
// directly: not that particular titles come back, but that the two batches
// differ and that they differ in the right direction.
public class TaskAdaptationLogicTests
{
    private static readonly IReadOnlyList<UserMode> Modes = [UserMode.Problem, UserMode.Parent, UserMode.Friend];
    private static readonly IReadOnlyList<string> Levels = RiskLevels.Scored;

    // ---------------------------------------------------------------------
    // Building histories
    // ---------------------------------------------------------------------

    // The templates the library would offer for this mode and level.
    private static List<TaskAdaptationLogic.TaskTemplate> Candidates(string level, UserMode mode)
    {
        var modeWire = UserModes.ToWire(mode);

        return [
            .. TaskAdaptationLogic.TaskTemplates
                .Where(template =>
                    template.Modes.Contains(modeWire, StringComparer.Ordinal)
                    && template.Levels.Contains(level, StringComparer.Ordinal)),
        ];
    }

    // A history of the library's own tasks, one per outcome, oldest first.
    //
    // Real tasks rather than invented ids, because what a person completed is
    // what the effort reference is read from. Drawn from the gentle half of
    // the pool, for two reasons: the library still has material the user has
    // not seen — a history covering every template exhausts it, which is the
    // "nothing new to generate" case and has its own tests below — and there
    // is still something harder to advance to.
    private static List<TaskCompletionRecord> History(string level, UserMode mode, IReadOnlyList<bool> outcomes)
    {
        var pool = Candidates(level, mode);
        var gentlestFirst = pool.OrderBy(template => template.Effort).ToList();
        var drawn = gentlestFirst.Take(Math.Max(1, pool.Count / 2)).ToList();

        return [
            .. outcomes.Select((outcome, index) => new TaskCompletionRecord(
                outcome,
                drawn[index % drawn.Count].Id,
                drawn[index % drawn.Count].Tag)),
        ];
    }

    // Someone who does what the plan asks.
    private static List<TaskCompletionRecord> KeepingUp(string level, UserMode mode, int days = 8) =>
        History(level, mode, [.. Enumerable.Repeat(true, days)]);

    // Someone who manages the first task and then very little. One completion
    // rather than none on purpose: it gives the method a category that
    // worked, which is what a reinforcing batch is supposed to return to.
    private static List<TaskCompletionRecord> FallingBehind(string level, UserMode mode, int days = 8) =>
        History(level, mode, [true, .. Enumerable.Repeat(false, days - 1)]);

    private static List<string> IdsOf(Adaptation adaptation) =>
        [.. adaptation.Tasks.Select(task => task.TemplateId)];

    private static double MeanEffort(Adaptation adaptation) =>
        adaptation.Tasks.Average(task => task.Effort);

    // ---------------------------------------------------------------------
    // The completion check: high and low histories diverge
    // ---------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void High_and_low_completion_produce_different_batches(string level, UserMode mode)
    {
        var strong = TaskAdaptationLogic.Adapt(KeepingUp(level, mode), level, mode);
        var weak = TaskAdaptationLogic.Adapt(FallingBehind(level, mode), level, mode);

        Assert.NotEqual(IdsOf(strong), IdsOf(weak));
    }

    // The direction of change, which is the whole feature.
    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Keeping_up_earns_a_harder_batch_than_falling_behind(string level, UserMode mode)
    {
        var strong = TaskAdaptationLogic.Adapt(KeepingUp(level, mode), level, mode);
        var weak = TaskAdaptationLogic.Adapt(FallingBehind(level, mode), level, mode);

        Assert.True(MeanEffort(strong) > MeanEffort(weak));
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void The_two_histories_are_read_as_the_opposite_directions(string level, UserMode mode)
    {
        Assert.Equal(
            TaskAdaptationLogic.Directions.Advance,
            TaskAdaptationLogic.Adapt(KeepingUp(level, mode), level, mode).Direction);

        Assert.Equal(
            TaskAdaptationLogic.Directions.Reinforce,
            TaskAdaptationLogic.Adapt(FallingBehind(level, mode), level, mode).Direction);
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void The_completion_rate_is_reported_as_measured(string level, UserMode mode)
    {
        var strong = TaskAdaptationLogic.Adapt(KeepingUp(level, mode, days: 8), level, mode);
        var weak = TaskAdaptationLogic.Adapt(FallingBehind(level, mode, days: 8), level, mode);

        Assert.Equal(1.0, strong.CompletionRate);
        Assert.Equal(1.0 / 8, weak.CompletionRate!.Value, precision: 10);
    }

    // ---------------------------------------------------------------------
    // Falling behind is never answered with more
    // ---------------------------------------------------------------------

    // The invariant the module exists to keep: a plan that escalates on
    // someone who is already missing tasks is how it becomes one more thing
    // they are failing at.
    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Falling_behind_never_aims_above_what_was_managed(string level, UserMode mode)
    {
        var weak = TaskAdaptationLogic.Adapt(FallingBehind(level, mode), level, mode);

        Assert.True(weak.TargetEffort <= weak.ManagedEffort);
    }

    // The same invariant as reached rather than aimed at. Stated as "the
    // gentlest available" rather than "never above what they managed"
    // because a batch can be larger than the pool's gentle end.
    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Falling_behind_gets_the_gentlest_tasks_the_library_holds(string level, UserMode mode)
    {
        var weak = TaskAdaptationLogic.Adapt(FallingBehind(level, mode), level, mode);

        var available = Candidates(level, mode).Select(template => template.Effort).OrderBy(effort => effort).ToList();

        Assert.Equal(
            available.Take(weak.Tasks.Count),
            weak.Tasks.Select(task => task.Effort).OrderBy(effort => effort));
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Falling_behind_repeats_something_that_worked(string level, UserMode mode)
    {
        var weak = TaskAdaptationLogic.Adapt(FallingBehind(level, mode), level, mode);

        Assert.Contains(weak.Tasks, task => task.Repeated);
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Completing_nothing_still_produces_the_gentlest_tasks_rather_than_none(string level, UserMode mode)
    {
        var nothing = History(level, mode, [.. Enumerable.Repeat(false, 6)]);
        var weak = TaskAdaptationLogic.Adapt(nothing, level, mode);

        var gentlest = Candidates(level, mode).Min(template => template.Effort);

        Assert.NotEmpty(weak.Tasks);
        Assert.Equal(TaskAdaptationLogic.Directions.Reinforce, weak.Direction);
        Assert.Equal(gentlest, weak.Tasks[0].Effort);
    }

    // ---------------------------------------------------------------------
    // Keeping up earns new material
    // ---------------------------------------------------------------------

    // Provided the library still has some, which the next test pins separately.
    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Keeping_up_brings_tasks_the_user_has_not_had(string level, UserMode mode)
    {
        var seen = Candidates(level, mode).Take(2).ToList();

        var done = seen
            .Select(template => new TaskCompletionRecord(true, template.Id, template.Tag))
            .ToList();

        var strong = TaskAdaptationLogic.Adapt(done, level, mode);

        Assert.Contains(strong.Tasks, task => !task.Repeated);
    }

    // Varied, not just harder: four connection tasks do not earn a fifth.
    [Fact]
    public void Keeping_up_moves_off_a_category_just_used()
    {
        const string level = RiskLevels.Moderate;
        const UserMode mode = UserMode.Problem;

        var connection = Candidates(level, mode)
            .Where(template => template.Tag == PlanGeneratorService.Tags.Connection)
            .ToList();

        Assert.NotEmpty(connection); // the fixture assumes the library has connection tasks here

        var done = connection
            .Select(template => new TaskCompletionRecord(true, template.Id, template.Tag))
            .ToList();

        var strong = TaskAdaptationLogic.Adapt(done, level, mode);

        Assert.Contains(strong.Tasks, task => task.Tag != PlanGeneratorService.Tags.Connection);
    }

    // ---------------------------------------------------------------------
    // Nothing new to generate
    // ---------------------------------------------------------------------

    // The validation requirement: repetition, never an empty list.
    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_user_who_has_seen_everything_still_gets_a_batch(string level, UserMode mode)
    {
        var pool = Candidates(level, mode);

        // Everything in the window seen and everything completed, so the
        // advancing path is the one that runs out of material.
        var seenEverything = pool
            .Select(template => new TaskCompletionRecord(true, template.Id, template.Tag))
            .TakeLast(TaskAdaptationLogic.HistoryWindow)
            .ToList();

        var adaptation = TaskAdaptationLogic.Adapt(seenEverything, level, mode);

        Assert.NotEmpty(adaptation.Tasks);
        Assert.Equal(TaskAdaptationLogic.TasksPerAdaptation[level], adaptation.Tasks.Count);
    }

    // The named fallback, on a mode and level whose library is small enough
    // to exhaust.
    [Fact]
    public void Running_out_of_new_tasks_repeats_the_last_successful_category()
    {
        const string level = RiskLevels.Low;
        const UserMode mode = UserMode.Friend;

        var pool = Candidates(level, mode);

        // the fixture assumes the whole pool fits the window
        Assert.True(pool.Count <= TaskAdaptationLogic.HistoryWindow);

        var done = pool
            .Select(template => new TaskCompletionRecord(true, template.Id, template.Tag))
            .ToList();

        var adaptation = TaskAdaptationLogic.Adapt(done, level, mode);

        Assert.Equal(TaskAdaptationLogic.Directions.Repeat, adaptation.Direction);
        Assert.NotEmpty(adaptation.Tasks);
        Assert.All(adaptation.Tasks, task => Assert.True(task.Repeated));

        // The category of the last thing they completed, come round again.
        Assert.Equal(pool[^1].Tag, adaptation.Tasks[0].Tag);
    }

    // No successful category to repeat is not a reason to return an empty batch.
    [Fact]
    public void Running_out_with_nothing_ever_completed_still_returns_tasks()
    {
        const string level = RiskLevels.Low;
        const UserMode mode = UserMode.Friend;

        var pool = Candidates(level, mode);

        var given = pool
            .Select(template => new TaskCompletionRecord(false, template.Id, template.Tag))
            .ToList();

        var adaptation = TaskAdaptationLogic.Adapt(given, level, mode);

        Assert.NotEmpty(adaptation.Tasks);
        Assert.All(adaptation.Tasks, task => Assert.True(task.Effort <= adaptation.ManagedEffort));
    }

    // ---------------------------------------------------------------------
    // A history with nothing in it
    // ---------------------------------------------------------------------

    // All of someone's days still ahead of them is not a fortnight of failure.
    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_plan_with_no_history_yet_gets_new_material_not_repeats(string level, UserMode mode)
    {
        var adaptation = TaskAdaptationLogic.Adapt([], level, mode);

        Assert.Equal(TaskAdaptationLogic.Directions.Steady, adaptation.Direction);
        Assert.Null(adaptation.CompletionRate);
        Assert.NotEmpty(adaptation.Tasks);
        Assert.All(adaptation.Tasks, task => Assert.False(task.Repeated));
    }

    // ---------------------------------------------------------------------
    // What a batch looks like
    // ---------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_batch_is_the_size_configured_for_the_level(string level, UserMode mode)
    {
        var adaptation = TaskAdaptationLogic.Adapt(KeepingUp(level, mode), level, mode);

        Assert.Equal(TaskAdaptationLogic.TasksPerAdaptation[level], adaptation.Tasks.Count);
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_batch_never_repeats_a_task_within_itself(string level, UserMode mode)
    {
        var ids = IdsOf(TaskAdaptationLogic.Adapt(KeepingUp(level, mode), level, mode));

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_batch_is_spread_over_the_days_ahead(string level, UserMode mode)
    {
        var tasks = TaskAdaptationLogic.Adapt(KeepingUp(level, mode), level, mode).Tasks;
        var offsets = tasks.Select(task => task.DayOffset).ToList();

        Assert.Equal(0, offsets[0]);
        Assert.Equal(offsets.OrderBy(offset => offset), offsets);
        Assert.All(offsets, offset => Assert.InRange(offset, 0, TaskAdaptationLogic.BatchDays - 1));
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Every_task_is_something_a_person_could_do(string level, UserMode mode)
    {
        foreach (var task in TaskAdaptationLogic.Adapt(KeepingUp(level, mode), level, mode).Tasks)
        {
            Assert.False(string.IsNullOrWhiteSpace(task.Title));
            Assert.False(string.IsNullOrWhiteSpace(task.Description));
            Assert.Contains(task.Tag, PlanGeneratorService.Tags.All);
            Assert.InRange(task.Effort, TaskAdaptationLogic.EffortMin, TaskAdaptationLogic.EffortMax);
        }
    }

    [Fact]
    public void A_caller_can_ask_for_a_different_number_of_tasks()
    {
        const string level = RiskLevels.Moderate;
        const UserMode mode = UserMode.Problem;

        var adaptation = TaskAdaptationLogic.Adapt(KeepingUp(level, mode), level, mode, count: 1);

        Assert.Single(adaptation.Tasks);
    }

    [Fact]
    public void A_batch_of_no_tasks_is_not_something_a_caller_may_ask_for()
    {
        Assert.Throws<TaskAdaptationException>(
            () => TaskAdaptationLogic.Adapt([], RiskLevels.Low, UserMode.Problem, count: 0));
    }

    // ---------------------------------------------------------------------
    // What the history is read as
    // ---------------------------------------------------------------------

    // An old bad fortnight is not held against someone forever.
    [Fact]
    public void Only_the_recent_window_counts()
    {
        const string level = RiskLevels.Moderate;
        const UserMode mode = UserMode.Problem;

        var oldFailures = History(level, mode, [.. Enumerable.Repeat(false, 20)]);
        var recentSuccesses = History(level, mode, [.. Enumerable.Repeat(true, TaskAdaptationLogic.HistoryWindow)]);

        var adaptation = TaskAdaptationLogic.Adapt([.. oldFailures, .. recentSuccesses], level, mode);

        Assert.Equal(1.0, adaptation.CompletionRate);
        Assert.Equal(TaskAdaptationLogic.Directions.Advance, adaptation.Direction);

        // And the reverse: recent failures are not offset by an old good run.
        var reversedRun = TaskAdaptationLogic.Adapt([.. recentSuccesses, .. oldFailures], level, mode);

        Assert.Equal(TaskAdaptationLogic.Directions.Reinforce, reversedRun.Direction);
    }

    // A row predating this feature carries no template id. It is still evidence.
    [Fact]
    public void A_task_whose_template_is_unknown_still_counts_toward_the_rate()
    {
        const string level = RiskLevels.Moderate;
        const UserMode mode = UserMode.Problem;

        var anonymous = Enumerable.Range(0, 8).Select(_ => new TaskCompletionRecord(true, null, null)).ToList();

        var adaptation = TaskAdaptationLogic.Adapt(anonymous, level, mode);

        Assert.Equal(1.0, adaptation.CompletionRate);
        Assert.Equal(TaskAdaptationLogic.Directions.Advance, adaptation.Direction);

        // Nothing is known about what they managed, so the batch does not
        // escalate off the baseline — a plan must not get harder on evidence
        // it cannot read.
        Assert.Equal(TaskAdaptationLogic.BaselineEffort, adaptation.ManagedEffort);
    }

    // Being handed a hard task is not the same as having done one.
    [Fact]
    public void A_task_that_was_given_but_not_done_does_not_raise_the_reference()
    {
        const string level = RiskLevels.High;
        const UserMode mode = UserMode.Problem;

        var hardest = Candidates(level, mode).MaxBy(template => template.Effort)!;

        var given = new List<TaskCompletionRecord> { new(false, hardest.Id, hardest.Tag) };

        Assert.Equal(
            TaskAdaptationLogic.BaselineEffort,
            TaskAdaptationLogic.Adapt(given, level, mode).ManagedEffort);
    }

    // ---------------------------------------------------------------------
    // Determinism, and the guarantees the library itself has to keep
    // ---------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void The_same_history_always_produces_the_same_batch(string level, UserMode mode)
    {
        var given = KeepingUp(level, mode);

        Assert.Equal(
            IdsOf(TaskAdaptationLogic.Adapt(given, level, mode)),
            IdsOf(TaskAdaptationLogic.Adapt(given, level, mode)));
    }

    // Without two difficulties to choose between, adaptation would be a no-op.
    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Adaptation_has_somewhere_to_move_for_every_mode_and_level(string level, UserMode mode)
    {
        var efforts = Candidates(level, mode).Select(template => template.Effort).ToHashSet();

        Assert.True(efforts.Count >= 2);
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_batch_never_contains_a_task_written_for_another_mode_or_level(string level, UserMode mode)
    {
        var allowed = Candidates(level, mode).Select(template => template.Id).ToHashSet();

        List<TaskCompletionRecord>[] histories = [[], KeepingUp(level, mode), FallingBehind(level, mode)];

        foreach (var given in histories)
        {
            Assert.True(IdsOf(TaskAdaptationLogic.Adapt(given, level, mode)).ToHashSet().IsSubsetOf(allowed));
        }
    }

    [Fact]
    public void An_unknown_level_is_refused_rather_than_guessed_at()
    {
        Assert.Throws<TaskAdaptationException>(
            () => TaskAdaptationLogic.Adapt([], "catastrophic", UserMode.Problem));
    }

    // ---------------------------------------------------------------------
    // Theory data
    // ---------------------------------------------------------------------

    public static IEnumerable<object[]> LevelAndModeCases() =>
        from level in Levels from mode in Modes select new object[] { level, mode };
}
