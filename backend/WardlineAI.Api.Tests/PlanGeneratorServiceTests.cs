using WardlineAI.Api.Services.ActionPlan;
using WardlineAI.Api.Services.RiskAssessment;

namespace WardlineAI.Api.Tests;

// Plan generation as a pure function, tested against PlanGeneratorService
// directly — no HTTP, no database.
//
// Ported from the Python AI service's test_planning.py (TASK-012), which
// covered this exact method before it moved to this backend. The spec's
// completion check is that low, moderate and high produce visibly different
// plans and that every task is a short concrete action, so those are
// asserted directly rather than by pinning particular titles.
public class PlanGeneratorServiceTests
{
    private static readonly IReadOnlyList<UserMode> Modes = [UserMode.Problem, UserMode.Parent, UserMode.Friend];
    private static readonly IReadOnlyList<string> Levels = RiskLevels.Scored;

    // The four essential (always-in-a-high-risk-plan) task ids, by the mode
    // they belong to — mirrors reading `essential` straight off the library
    // in Python; see PlanGeneratorService.TaskTemplate's own internal
    // visibility note for why this file can also read the library directly
    // where a test is genuinely about the library rather than about Generate.
    private static readonly IReadOnlyDictionary<UserMode, string[]> EssentialIdsByMode =
        new Dictionary<UserMode, string[]>
        {
            [UserMode.Problem] = ["tell-one-adult", "save-a-helpline"],
            [UserMode.Parent] = ["parent-contact-specialist"],
            [UserMode.Friend] = ["friend-tell-an-adult"],
        };

    // A user whose score was driven entirely by how often they use.
    private static readonly IReadOnlyDictionary<string, RiskScoreDimension> UseDriven =
        BreakdownOf((RiskDimensions.SubstanceUseFrequency, 1.0));

    // One whose score came from how they feel, not what they do.
    private static readonly IReadOnlyDictionary<string, RiskScoreDimension> MoodDriven =
        BreakdownOf((RiskDimensions.DepressiveSymptoms, 1.0), (RiskDimensions.MentalState, 1.0));

    private readonly PlanGeneratorService _generator = new();

    private List<string> IdsFor(
        string level, UserMode mode = UserMode.Problem, IReadOnlyDictionary<string, RiskScoreDimension>? breakdown = null) =>
        [.. _generator.Generate(level, mode, breakdown).Tasks.Select(task => task.TemplateId)];

    private static Dictionary<string, RiskScoreDimension> BreakdownOf(params (string Dimension, double? Ratio)[] entries) =>
        new(
            entries.Select(entry => new KeyValuePair<string, RiskScoreDimension>(
                entry.Dimension,
                new RiskScoreDimension(1, 0, 1, entry.Ratio, 0, 0, 0))),
            StringComparer.Ordinal);

    // ---------------------------------------------------------------------
    // Plans differ by risk level
    // ---------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(ModeCases))]
    public void The_three_levels_produce_different_plans(UserMode mode)
    {
        var plans = Levels.ToDictionary(level => level, level => IdsFor(level, mode, UseDriven));

        Assert.NotEqual(plans[RiskLevels.Low], plans[RiskLevels.Moderate]);
        Assert.NotEqual(plans[RiskLevels.Moderate], plans[RiskLevels.High]);
        Assert.NotEqual(plans[RiskLevels.Low], plans[RiskLevels.High]);
    }

    // Visibly different, not one task swapped.
    [Theory]
    [MemberData(nameof(ModeCases))]
    public void A_low_risk_plan_shares_little_with_a_high_risk_one(UserMode mode)
    {
        var low = IdsFor(RiskLevels.Low, mode, UseDriven).ToHashSet();
        var high = IdsFor(RiskLevels.High, mode, UseDriven).ToHashSet();

        Assert.True(low.Intersect(high).Count() < Math.Min(low.Count, high.Count));
    }

    [Theory]
    [MemberData(nameof(ModeCases))]
    public void Each_level_gets_the_number_of_tasks_configured_for_it(UserMode mode) =>
        Assert.All(Levels, level => Assert.Equal(
            PlanGeneratorService.TasksPerLevel[level], IdsFor(level, mode).Count));

    // A crisis task in a low-risk plan would read as an alarm nobody raised.
    [Theory]
    [MemberData(nameof(ModeCases))]
    public void A_low_risk_plan_contains_no_essential_task(UserMode mode)
    {
        var essential = EssentialIdsByMode.Values.SelectMany(ids => ids);

        Assert.Empty(IdsFor(RiskLevels.Low, mode, UseDriven).Intersect(essential));
    }

    // The safety rule: at high risk, help-seeking is in the plan whatever
    // drove the score. Without this, a score driven purely by frequency of
    // use would crowd "tell someone" out by ranking.
    [Theory]
    [MemberData(nameof(ModeAndBreakdownCases))]
    public void A_high_risk_plan_always_offers_a_way_to_get_help(
        UserMode mode, IReadOnlyDictionary<string, RiskScoreDimension>? breakdown)
    {
        var plan = _generator.Generate(RiskLevels.High, mode, breakdown);

        Assert.Contains(plan.Tasks, task => task.Tag == PlanGeneratorService.Tags.Support);
    }

    [Theory]
    [MemberData(nameof(ModeCases))]
    public void Every_essential_task_for_a_level_is_in_the_plan(UserMode mode)
    {
        var essential = EssentialIdsByMode[mode];
        var high = IdsFor(RiskLevels.High, mode, UseDriven);

        Assert.All(essential, id => Assert.Contains(id, high));
    }

    // ---------------------------------------------------------------------
    // Plans differ by mode
    // ---------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(LevelCases))]
    public void The_three_modes_produce_different_plans(string level)
    {
        var plans = Modes.Select(mode => IdsFor(level, mode, UseDriven)).ToList();

        Assert.Equal(Modes.Count, plans.Select(ids => string.Join('|', ids)).Distinct().Count());
    }

    // A parent is never handed a task written for the young person.
    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_plan_only_contains_tasks_written_for_that_mode(string level, UserMode mode)
    {
        var byId = PlanGeneratorService.TaskTemplates.ToDictionary(template => template.Id);
        var wire = UserModes.ToWire(mode);

        Assert.All(IdsFor(level, mode, UseDriven), id => Assert.Contains(wire, byId[id].Modes));
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_plan_only_contains_tasks_appropriate_to_that_level(string level, UserMode mode)
    {
        var byId = PlanGeneratorService.TaskTemplates.ToDictionary(template => template.Id);

        Assert.All(IdsFor(level, mode, UseDriven), id => Assert.Contains(level, byId[id].Levels));
    }

    // No combination may leave the user with an empty or half-empty screen.
    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Every_mode_and_level_produces_a_full_plan(string level, UserMode mode) =>
        Assert.Equal(PlanGeneratorService.TasksPerLevel[level], _generator.Generate(level, mode).Tasks.Count);

    // ---------------------------------------------------------------------
    // Personalisation by what the assessment flagged
    // ---------------------------------------------------------------------

    [Fact]
    public void Two_people_at_the_same_level_get_different_plans_for_different_reasons()
    {
        var use = IdsFor(RiskLevels.Moderate, breakdown: UseDriven);
        var mood = IdsFor(RiskLevels.Moderate, breakdown: MoodDriven);

        Assert.NotEqual(use, mood);
    }

    [Fact]
    public void A_flagged_dimension_pulls_its_tasks_into_the_plan()
    {
        var plan = _generator.Generate(RiskLevels.Moderate, UserMode.Problem, UseDriven);

        Assert.Contains(plan.Tasks, task => task.Dimension == RiskDimensions.SubstanceUseFrequency);
    }

    // None means not asked, and must not be read as a ratio at either end.
    [Fact]
    public void An_unanswered_dimension_does_not_rank_as_a_perfect_answer()
    {
        var absent = IdsFor(RiskLevels.Moderate, breakdown: BreakdownOf((RiskDimensions.SocialContacts, null)));
        var empty = IdsFor(RiskLevels.Moderate, breakdown: BreakdownOf());

        Assert.Equal(empty, absent);
    }

    [Fact]
    public void A_ratio_outside_zero_to_one_cannot_distort_the_ranking()
    {
        var absurd = IdsFor(RiskLevels.Moderate, breakdown: BreakdownOf((RiskDimensions.SubstanceUseFrequency, 99.0)));
        var capped = IdsFor(RiskLevels.Moderate, breakdown: BreakdownOf((RiskDimensions.SubstanceUseFrequency, 1.0)));

        Assert.Equal(capped, absurd);
    }

    [Fact]
    public void A_breakdown_naming_something_unknown_is_ignored_not_fatal()
    {
        var unknown = IdsFor(RiskLevels.Moderate, breakdown: BreakdownOf(("astrology", 1.0)));
        var empty = IdsFor(RiskLevels.Moderate, breakdown: BreakdownOf());

        Assert.Equal(empty, unknown);
    }

    // ---------------------------------------------------------------------
    // Every task is a short, concrete action
    // ---------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Every_task_is_short_and_says_something(string level, UserMode mode) =>
        Assert.All(_generator.Generate(level, mode, UseDriven).Tasks, task =>
        {
            Assert.False(string.IsNullOrWhiteSpace(task.Title));
            Assert.False(string.IsNullOrWhiteSpace(task.Description));

            // Short enough to read on a phone at a glance, which is the
            // whole point of a plan made of small steps.
            Assert.True(task.Title.Length <= 60);
            Assert.True(task.Description.Length <= 160);
        });

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void No_task_appears_twice_in_a_plan(string level, UserMode mode)
    {
        var ids = IdsFor(level, mode, UseDriven);

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Every_task_carries_a_known_tag(string level, UserMode mode) =>
        Assert.All(_generator.Generate(level, mode).Tasks, task => Assert.Contains(task.Tag, PlanGeneratorService.Tags.All));

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_task_names_a_real_dimension_or_none_at_all(string level, UserMode mode) =>
        Assert.All(
            _generator.Generate(level, mode, UseDriven).Tasks,
            task => Assert.True(task.Dimension is null || RiskDimensions.All.Contains(task.Dimension)));

    // ---------------------------------------------------------------------
    // The shape of a week
    // ---------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_plan_covers_roughly_a_week(string level, UserMode mode)
    {
        var plan = _generator.Generate(level, mode);

        Assert.Equal(PlanGeneratorService.PlanDays, plan.Days);
        Assert.All(plan.Tasks, task => Assert.True(task.DayOffset >= 0 && task.DayOffset < plan.Days));
    }

    // The user must never open the plan and find the first task is on Thursday.
    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void Something_is_doable_today(string level, UserMode mode) =>
        Assert.Contains(_generator.Generate(level, mode).Tasks, task => task.DayOffset == 0);

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void No_day_is_overloaded(string level, UserMode mode)
    {
        var perDay = _generator.Generate(level, mode).Tasks
            .GroupBy(task => task.DayOffset)
            .ToDictionary(group => group.Key, group => group.Count());

        Assert.True(perDay.Values.Max() <= PlanGeneratorService.MaxTasksPerDay);
    }

    [Theory]
    [MemberData(nameof(LevelAndModeCases))]
    public void A_plan_is_titled(string level, UserMode mode) =>
        Assert.False(string.IsNullOrWhiteSpace(_generator.Generate(level, mode).Title));

    // ---------------------------------------------------------------------
    // Determinism and refusals
    // ---------------------------------------------------------------------

    [Fact]
    public void The_same_assessment_always_produces_the_same_plan()
    {
        var first = _generator.Generate(RiskLevels.High, UserMode.Problem, UseDriven);

        // Field by field rather than GeneratedPlan.Equals: its own equality
        // compares Tasks as an IReadOnlyList, which — like an array or a
        // List<T> — compares by reference, not by content, so two separately
        // generated but identical plans would never satisfy it regardless of
        // whether generation is actually deterministic.
        Assert.All(Enumerable.Range(0, 5), _ =>
        {
            var again = _generator.Generate(RiskLevels.High, UserMode.Problem, UseDriven);

            Assert.Equal(first.Title, again.Title);
            Assert.Equal(first.Level, again.Level);
            Assert.Equal(first.Mode, again.Mode);
            Assert.Equal(first.Days, again.Days);
            Assert.Equal(
                first.Tasks.Select(task => (task.TemplateId, task.Dimension, task.DayOffset)),
                again.Tasks.Select(task => (task.TemplateId, task.Dimension, task.DayOffset)));
        });
    }

    [Fact]
    public void An_unknown_level_is_refused_rather_than_planned_around()
    {
        var error = Assert.Throws<PlanGenerationException>(
            () => _generator.Generate("catastrophic", UserMode.Problem));

        Assert.Contains("not a risk level", error.Message, StringComparison.Ordinal);
    }

    // "pending" is the absence of a level, not one of them.
    [Fact]
    public void A_pending_assessment_has_no_plan_to_generate()
    {
        var error = Assert.Throws<PlanGenerationException>(
            () => _generator.Generate(RiskLevels.Pending, UserMode.Problem));

        Assert.Contains("not a risk level", error.Message, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------------
    // The library itself
    // ---------------------------------------------------------------------

    [Fact]
    public void Every_template_id_is_unique()
    {
        var ids = PlanGeneratorService.TaskTemplates.Select(template => template.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    // A template nobody can be shown is a typo, not a feature.
    [Fact]
    public void Every_template_is_reachable_from_some_mode_and_level()
    {
        var modeWires = Modes.Select(UserModes.ToWire).ToHashSet();

        Assert.All(PlanGeneratorService.TaskTemplates, template =>
        {
            Assert.NotEmpty(template.Modes);
            Assert.NotEmpty(template.Levels);
            Assert.True(template.Modes.All(modeWires.Contains), template.Id);
            Assert.True(template.Levels.All(Levels.Contains), template.Id);
        });
    }

    [Fact]
    public void Every_template_names_only_real_dimensions() =>
        Assert.All(
            PlanGeneratorService.TaskTemplates,
            template => Assert.True(template.Dimensions.All(RiskDimensions.All.Contains), template.Id));

    [Fact]
    public void Every_level_has_a_title_in_every_mode() =>
        Assert.All(Modes, mode => Assert.All(Levels, level =>
            Assert.False(string.IsNullOrWhiteSpace(PlanGeneratorService.PlanTitles[UserModes.ToWire(mode)][level]))));

    // ---------------------------------------------------------------------
    // Theory data
    // ---------------------------------------------------------------------

    public static IEnumerable<object[]> ModeCases() => Modes.Select(mode => new object[] { mode });

    public static IEnumerable<object[]> LevelCases() => Levels.Select(level => new object[] { level });

    public static IEnumerable<object[]> LevelAndModeCases() =>
        from level in Levels from mode in Modes select new object[] { level, mode };

    public static IEnumerable<object[]> ModeAndBreakdownCases() =>
        from mode in Modes
        from breakdown in new IReadOnlyDictionary<string, RiskScoreDimension>?[] { UseDriven, MoodDriven, BreakdownOf(), null }
        select new object[] { mode, breakdown! };
}
