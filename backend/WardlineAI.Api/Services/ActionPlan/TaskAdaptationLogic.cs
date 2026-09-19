namespace WardlineAI.Api.Services.ActionPlan;

// One task the user was given, and what became of it.
//
// Ordered oldest first by the caller. Order is the only notion of time this
// method has — deliberately, so that "most recent" cannot depend on a clock,
// a timezone, or how the backend happens to store a date. TemplateId and Tag
// are both nullable because a task row predating this feature carries
// neither; the record still counts toward the completion rate even then.
public sealed record TaskCompletionRecord(bool Completed, string? TemplateId, string? Tag);

// Choosing tomorrow's tasks from how the last two weeks actually went.
//
// Ported from the Python AI service's former app/adaptation.py,
// app/adaptation_config.py and the adaptation-only slice of
// app/plan_templates.py (TASK-013's original AI-service half): growing an
// existing plan by completion history turned out not to be different enough
// from ranking an initial one (PlanGeneratorService.Generate) to justify a
// second networked service and a second, independently maintained template
// library. Both are pure functions over a template library now owned here.
//
// Pure on purpose, the same reasoning as PlanGeneratorService.Generate: no
// clock, no database, nothing that stops a unit test exercising it directly.
// TaskAdaptationService supplies the history and stores what comes back; it
// does not decide what the next tasks are, how hard they should be, or which
// of them repeat.
//
// The method, in full:
//
// 1. The completion rate over the recent window puts the batch in one of
//    three directions. Keeping up earns Advance; falling behind earns
//    Reinforce; in between is Steady.
// 2. A reference effort is taken from the history — the hardest thing the
//    person actually completed. Nothing they merely received counts, only
//    what they did.
// 3. Advance aims one step above that, steady aims at it, reinforce aims
//    below it. Reinforce never aims above it, whatever else is true, and
//    reaches past it only when the library has run out of gentler tasks to
//    fill the batch with.
// 4. Candidates are ranked for that direction: advance prefers unseen tasks
//    near the target effort with a tag they have not just had; reinforce
//    prefers the gentlest tasks and the ones they already completed.
// 5. The level's batch size is taken in that order and spread over the days
//    ahead.
//
// Falling behind never produces a harder list — the one invariant worth
// stating as a rule rather than as a consequence.
//
// Deterministic: the same history produces the same batch, and ties break on
// the library's own order rather than on anything that varies between calls.
public static class TaskAdaptationLogic
{
    // ---------------------------------------------------------------------
    // What "recent" means
    // ---------------------------------------------------------------------

    // How many of the most recent tasks the completion rate is measured
    // over. Roughly two weeks of a one-task-a-day plan: short enough that a
    // bad fortnight is not held against someone forever, long enough that
    // one missed day does not move the plan.
    public const int HistoryWindow = 14;

    // How many of the most recent tasks count as "recently used" when
    // ranking for variety. Smaller than the window on purpose: a tag is
    // stale sooner than an outcome is.
    public const int RecentTagWindow = 5;

    // ---------------------------------------------------------------------
    // Keeping up, and falling behind
    // ---------------------------------------------------------------------

    // The share of recent tasks completed that earns a harder, more varied
    // batch. Not 1.0: a plan that only advances for someone who has never
    // missed a day would never advance for anyone real.
    public const double StrongCompletion = 0.7;

    // At or below this, the next batch gets simpler and repeats what
    // worked. The gap between the two thresholds is the steady band — same
    // difficulty, new material — which is where most people should sit most
    // of the time.
    public const double WeakCompletion = 0.4;

    // ---------------------------------------------------------------------
    // The directions a batch can take
    // ---------------------------------------------------------------------

    public static class Directions
    {
        // Harder and more varied: the person is keeping up.
        public const string Advance = "advance";

        // New material at the difficulty they are already managing.
        public const string Steady = "steady";

        // Simpler, and repeating what they actually completed.
        public const string Reinforce = "reinforce";

        // The library has nothing left they have not already seen, so the
        // most recently successful category comes round again. Reported
        // separately from the three above because it is a fact about the
        // library, not about the person.
        public const string Repeat = "repeat";
    }

    // ---------------------------------------------------------------------
    // How big a batch is
    // ---------------------------------------------------------------------

    // How many tasks a single adaptation adds, by risk level. Smaller than a
    // whole plan, because this runs every night: the plan grows a little
    // each day rather than being replaced. High risk gets the fewest for the
    // same reason it gets fewer tasks in the first place — least capacity
    // for a wall of homework, not least need.
    public static readonly IReadOnlyDictionary<string, int> TasksPerAdaptation =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [RiskLevels.Low] = 2,
            [RiskLevels.Moderate] = 3,
            [RiskLevels.High] = 2,
        };

    // At most this many of a batch's tasks land on one day, matching the
    // plan's own rule so an adapted list reads like the original.
    public const int MaxTasksPerDay = 1;

    // How many days a batch is spread over before wrapping. A batch is for
    // the days just ahead, so this is short by design.
    public const int BatchDays = 3;

    // ---------------------------------------------------------------------
    // How much a task asks of someone
    // ---------------------------------------------------------------------
    //
    // The scale is about activation, not about virtue. A stretch task is not
    // a better task; it is one that costs more to start, so it is the wrong
    // thing to hand someone who is already missing the gentle ones.

    public const int EffortGentle = 1; // A few minutes, alone, nothing to arrange.
    public const int EffortSteady = 2; // An ordinary day's action, or one other person.
    public const int EffortStretch = 3; // Courage, or a conversation that could go badly.

    public const int EffortMin = EffortGentle;
    public const int EffortMax = EffortStretch;

    // The effort assumed for someone with nothing completed yet — a new
    // plan, or a fortnight of misses. The gentlest thing the library offers,
    // never a guess that they can manage more.
    public const int BaselineEffort = EffortMin;

    // ---------------------------------------------------------------------
    // The library
    // ---------------------------------------------------------------------

    private static readonly IReadOnlyList<string> AllLevels = RiskLevels.Scored;

    // One concrete action a batch can contain.
    //
    // internal rather than private, the same reasoning as
    // PlanGeneratorService.TaskTemplate: a test asserting the library's own
    // integrity (every id unique, every dimension real, every mode/level
    // pair reachable) reads the raw library directly rather than going
    // through Adapt.
    internal sealed record TaskTemplate(
        string Id,
        string Title,
        string Description,
        string Tag,
        IReadOnlyList<string> Dimensions,
        IReadOnlyList<string> Levels,
        IReadOnlyList<string> Modes,
        int Effort);

    // Order matters only as a deterministic tie-break between tasks that
    // score equally, so a batch never changes between two identical calls.
    internal static readonly IReadOnlyList<TaskTemplate> TaskTemplates =
    [
        // ---- Mode: problem — the young person themselves -----------------
        new TaskTemplate(
            "talk-to-one-person",
            "Говори с един човек днес",
            "Само един. Може да е приятел, брат, сестра или учител — за каквото и да е.",
            PlanGeneratorService.Tags.Connection,
            [RiskDimensions.SocialContacts, RiskDimensions.DepressiveSymptoms],
            AllLevels,
            [UserModes.Problem],
            EffortSteady),
        new TaskTemplate(
            "change-your-route",
            "Смени маршрута си днес",
            "Върви по друга улица до вкъщи. Дори една спирка по-рано върши работа.",
            PlanGeneratorService.Tags.Environment,
            [RiskDimensions.SubstanceUseFrequency],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Problem],
            EffortGentle),
        new TaskTemplate(
            "avoid-one-place",
            "Избягай от едно място тази седмица",
            "Помисли къде най-често се случва. Този път мини покрай него.",
            PlanGeneratorService.Tags.Environment,
            [RiskDimensions.SubstanceUseFrequency, RiskDimensions.SocialContacts],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Problem],
            EffortStretch),
        new TaskTemplate(
            "move-20-minutes",
            "Раздвижи се 20 минути",
            "Ходене, колело, каквото ти е под ръка. Броят се и 20 минути пеша.",
            PlanGeneratorService.Tags.Body,
            [RiskDimensions.MentalState, RiskDimensions.DepressiveSymptoms],
            AllLevels,
            [UserModes.Problem],
            EffortSteady),
        new TaskTemplate(
            "write-three-lines",
            "Запиши три реда в дневника",
            "Как мина денят. Три реда стигат — никой друг няма да ги чете.",
            PlanGeneratorService.Tags.Reflection,
            [RiskDimensions.MentalState, RiskDimensions.DepressiveSymptoms],
            AllLevels,
            [UserModes.Problem],
            EffortGentle),
        new TaskTemplate(
            "one-hour-earlier",
            "Легни един час по-рано тази вечер",
            "Телефонът остава в другата стая. Утрото е различно, когато си спал.",
            PlanGeneratorService.Tags.Routine,
            [RiskDimensions.MentalState, RiskDimensions.SchoolProblems],
            AllLevels,
            [UserModes.Problem],
            EffortSteady),
        new TaskTemplate(
            "one-school-task",
            "Свърши едно училищно задължение",
            "Най-малкото, което си отлагал. Едно е достатъчно за днес.",
            PlanGeneratorService.Tags.Routine,
            [RiskDimensions.SchoolProblems],
            [RiskLevels.Low, RiskLevels.Moderate],
            [UserModes.Problem],
            EffortSteady),
        new TaskTemplate(
            "eat-with-family",
            "Яж веднъж заедно със семейството",
            "Едно ядене на масата, без телефони. Не е нужно да се говори за нищо тежко.",
            PlanGeneratorService.Tags.Connection,
            [RiskDimensions.FamilyEnvironment],
            [RiskLevels.Low, RiskLevels.Moderate],
            [UserModes.Problem],
            EffortSteady),
        new TaskTemplate(
            "tell-one-adult",
            "Кажи на един възрастен, на когото вярваш",
            "Родител, роднина, учител, треньор. Не е нужно да казваш всичко наведнъж.",
            PlanGeneratorService.Tags.Support,
            [RiskDimensions.FamilyEnvironment, RiskDimensions.DepressiveSymptoms],
            [RiskLevels.High],
            [UserModes.Problem],
            EffortStretch),
        new TaskTemplate(
            "save-a-helpline",
            "Запиши си един телефон за помощ",
            "Запази го в телефона си днес, за да го има, когато потрябва.",
            PlanGeneratorService.Tags.Support,
            [RiskDimensions.DepressiveSymptoms, RiskDimensions.MentalState],
            [RiskLevels.High],
            [UserModes.Problem],
            EffortGentle),
        new TaskTemplate(
            "plan-one-evening",
            "Планирай едно вечерно занимание",
            "Нещо, което правиш вместо. Филм, тренировка, разходка — реши го предварително.",
            PlanGeneratorService.Tags.Routine,
            [RiskDimensions.SubstanceUseFrequency, RiskDimensions.SocialContacts],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Problem],
            EffortSteady),
        new TaskTemplate(
            "read-one-article",
            "Прочети един кратък материал",
            "Пет минути четене в раздел Обучение. Само едно нещо, което не си знаел.",
            PlanGeneratorService.Tags.Learning,
            [],
            [RiskLevels.Low],
            [UserModes.Problem],
            EffortGentle),
        new TaskTemplate(
            "keep-what-works",
            "Запиши какво ти помага",
            "Едно нещо, което вече ти действа добре. Ще ти трябва в по-тежък ден.",
            PlanGeneratorService.Tags.Reflection,
            [],
            [RiskLevels.Low],
            [UserModes.Problem],
            EffortGentle),

        // ---- Mode: parent --------------------------------------------------
        new TaskTemplate(
            "parent-ask-open-question",
            "Задай един отворен въпрос",
            "Не \"взимаш ли\", а \"как беше днес\". Изслушай отговора докрай.",
            PlanGeneratorService.Tags.Connection,
            [RiskDimensions.FamilyEnvironment],
            AllLevels,
            [UserModes.Parent],
            EffortSteady),
        new TaskTemplate(
            "parent-eat-together",
            "Организирай едно ядене заедно",
            "Без телефони и без разпит. Присъствието върши повече от въпросите.",
            PlanGeneratorService.Tags.Routine,
            [RiskDimensions.FamilyEnvironment],
            AllLevels,
            [UserModes.Parent],
            EffortSteady),
        new TaskTemplate(
            "parent-listen-without-fixing",
            "Изслушай веднъж, без да поправяш",
            "Този път без съвет и без реакция. Само чуй какво казва.",
            PlanGeneratorService.Tags.Connection,
            [RiskDimensions.FamilyEnvironment, RiskDimensions.MentalState],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Parent],
            EffortStretch),
        new TaskTemplate(
            "parent-learn-signs",
            "Прочети за признаците",
            "Пет минути в раздел Обучение — какво е тревожно и какво е нормално за възрастта.",
            PlanGeneratorService.Tags.Learning,
            [],
            AllLevels,
            [UserModes.Parent],
            EffortGentle),
        new TaskTemplate(
            "parent-talk-to-school",
            "Свържи се с класния ръководител",
            "Един разговор за това как е в училище. Без обвинения, само информация.",
            PlanGeneratorService.Tags.Support,
            [RiskDimensions.SchoolProblems],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Parent],
            EffortStretch),
        new TaskTemplate(
            "parent-contact-specialist",
            "Потърси специалист тази седмица",
            "Психолог или консултант. Обаждането е достатъчно за първа стъпка.",
            PlanGeneratorService.Tags.Support,
            [RiskDimensions.DepressiveSymptoms, RiskDimensions.MentalState],
            [RiskLevels.High],
            [UserModes.Parent],
            EffortStretch),
        new TaskTemplate(
            "parent-take-care-of-yourself",
            "Отдели един час за себе си",
            "Не можеш да помагаш от празно. Един час, който е само твой.",
            PlanGeneratorService.Tags.Body,
            [],
            AllLevels,
            [UserModes.Parent],
            EffortGentle),
        new TaskTemplate(
            "parent-agree-one-rule",
            "Договорете едно правило заедно",
            "Едно, което и двамата приемате. Заедно означава и той да каже нещо.",
            PlanGeneratorService.Tags.Routine,
            [RiskDimensions.FamilyEnvironment, RiskDimensions.SubstanceUseFrequency],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Parent],
            EffortStretch),
        new TaskTemplate(
            "parent-note-what-changed",
            "Запиши какво се промени",
            "Едно нещо, което забелязваш тази седмица — добро или тревожно.",
            PlanGeneratorService.Tags.Reflection,
            [],
            [RiskLevels.Low, RiskLevels.Moderate],
            [UserModes.Parent],
            EffortGentle),
        new TaskTemplate(
            "parent-know-the-friends",
            "Опознай един от приятелите му",
            "Кой е, откъде се знаят. Без проверка — просто интерес.",
            PlanGeneratorService.Tags.Connection,
            [RiskDimensions.SocialContacts],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Parent],
            EffortSteady),

        // ---- Mode: friend ----------------------------------------------------
        new TaskTemplate(
            "friend-check-in",
            "Пиши му днес",
            "Едно съобщение. \"Как си?\" е достатъчно начало.",
            PlanGeneratorService.Tags.Connection,
            [RiskDimensions.SocialContacts, RiskDimensions.DepressiveSymptoms],
            AllLevels,
            [UserModes.Friend],
            EffortGentle),
        new TaskTemplate(
            "friend-do-something-together",
            "Направете нещо заедно тази седмица",
            "Каквото правехте и преди. Не е нужно да е разговор за проблема.",
            PlanGeneratorService.Tags.Routine,
            [RiskDimensions.SocialContacts, RiskDimensions.SubstanceUseFrequency],
            AllLevels,
            [UserModes.Friend],
            EffortSteady),
        new TaskTemplate(
            "friend-listen-without-judging",
            "Изслушай без да съдиш",
            "Без съвети и без лекции. Просто остани, докато говори.",
            PlanGeneratorService.Tags.Connection,
            [RiskDimensions.MentalState, RiskDimensions.DepressiveSymptoms],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Friend],
            EffortStretch),
        new TaskTemplate(
            "friend-learn-what-helps",
            "Прочети какво помага и какво не",
            "Пет минути в раздел Обучение. Някои неща с добро намерение вредят.",
            PlanGeneratorService.Tags.Learning,
            [],
            AllLevels,
            [UserModes.Friend],
            EffortGentle),
        new TaskTemplate(
            "friend-tell-an-adult",
            "Кажи на един възрастен",
            "Това не е предателство. Има неща, които не се носят от един приятел.",
            PlanGeneratorService.Tags.Support,
            [RiskDimensions.DepressiveSymptoms, RiskDimensions.MentalState],
            [RiskLevels.High],
            [UserModes.Friend],
            EffortStretch),
        new TaskTemplate(
            "friend-save-a-helpline",
            "Запиши си телефон за помощ",
            "За да го имаш подръка, ако някой ден потрябва бързо.",
            PlanGeneratorService.Tags.Support,
            [RiskDimensions.DepressiveSymptoms],
            [RiskLevels.High],
            [UserModes.Friend],
            EffortGentle),
        new TaskTemplate(
            "friend-invite-somewhere-else",
            "Предложи друго място",
            "Там, където обикновено се събирате, невинаги помага. Предложи алтернатива.",
            PlanGeneratorService.Tags.Environment,
            [RiskDimensions.SubstanceUseFrequency, RiskDimensions.SocialContacts],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Friend],
            EffortSteady),
        new TaskTemplate(
            "friend-take-care-of-yourself",
            "Провери и себе си",
            "Да подкрепяш някого е тежко. Един час този уикенд е за теб.",
            PlanGeneratorService.Tags.Body,
            [],
            AllLevels,
            [UserModes.Friend],
            EffortGentle),
        new TaskTemplate(
            "friend-note-what-you-noticed",
            "Запиши какво забеляза",
            "Едно нещо, което ти е направило впечатление тази седмица.",
            PlanGeneratorService.Tags.Reflection,
            [],
            [RiskLevels.Low, RiskLevels.Moderate],
            [UserModes.Friend],
            EffortGentle),
    ];

    // ---------------------------------------------------------------------
    // Selection
    // ---------------------------------------------------------------------

    // Chooses the next batch of tasks for someone partway through a plan.
    //
    // ``history`` is their recent tasks, oldest first; only tasks whose day
    // has passed belong in it, so a plan's unstarted days are not counted as
    // failures. ``count`` overrides the level's batch size, for a caller
    // that wants one task rather than the usual few.
    //
    // Never returns an empty batch. If the library has nothing the user has
    // not already seen, the most recently successful category comes round
    // again: repetition is a worse outcome than novelty and a far better one
    // than a plan that appears to have quietly stopped.
    //
    // Throws TaskAdaptationException for a level this method does not adapt
    // for. ``mode`` cannot be invalid — it is a UserMode, not a string — so
    // there is no equivalent check for it. TaskAdaptationService only ever
    // calls this with a level already confirmed scored, so reaching that
    // exception is a bug in this library's coverage, not a request the
    // caller failed to validate.
    public static Adaptation Adapt(
        IReadOnlyList<TaskCompletionRecord> history,
        string level,
        UserMode mode,
        int? count = null)
    {
        if (!RiskLevels.Scored.Contains(level, StringComparer.Ordinal))
        {
            throw new TaskAdaptationException($"'{level}' is not a risk level this service adapts for.");
        }

        var modeWire = UserModes.ToWire(mode);

        var recent = Recent(history);

        var candidates = TaskTemplates
            .Where(template =>
                template.Modes.Contains(modeWire, StringComparer.Ordinal)
                && template.Levels.Contains(level, StringComparer.Ordinal))
            .ToList();

        if (candidates.Count == 0)
        {
            // Unreachable with the library as written — every mode/level
            // pair is covered, and a test pins that for all of them.
            throw new TaskAdaptationException(
                $"No task templates exist for mode '{modeWire}' at level '{level}'.");
        }

        var wanted = BatchSize(level, count);

        var rate = CompletionRate(recent);
        var direction = Direction(rate);

        var efforts = TaskTemplates.ToDictionary(template => template.Id, template => template.Effort, StringComparer.Ordinal);
        var managed = ManagedEffort(recent, efforts);
        var target = TargetEffort(direction, managed);

        var seen = recent
            .Where(record => record.TemplateId is not null)
            .Select(record => record.TemplateId!)
            .ToHashSet(StringComparer.Ordinal);

        List<TaskTemplate> chosen;

        if (direction == Directions.Reinforce)
        {
            var completed = recent
                .Where(record => record.Completed && record.TemplateId is not null)
                .Select(record => record.TemplateId!)
                .ToHashSet(StringComparer.Ordinal);

            var successfulTags = recent
                .Where(record => record.Completed && record.Tag is not null)
                .Select(record => record.Tag!)
                .ToHashSet(StringComparer.Ordinal);

            // Anything harder than they have actually managed sinks to the
            // bottom, whatever the rest of the order says about it. It is
            // reached only when the library has nothing gentler left to give
            // — a batch of three from a pool holding two gentle tasks has to
            // take its third from somewhere, and taking it from the bottom
            // of this order is the least bad way to do that.
            chosen = candidates
                .Select((template, index) => (template, index))
                .OrderBy(pair => pair.template.Effort > managed)
                .ThenBy(pair => pair.template.Effort)
                .ThenBy(pair => completed.Contains(pair.template.Id) ? 0 : 1)
                .ThenBy(pair => successfulTags.Contains(pair.template.Tag) ? 0 : 1)
                .ThenBy(pair => pair.index)
                .Take(wanted)
                .Select(pair => pair.template)
                .ToList();
        }
        else if (candidates.All(template => seen.Contains(template.Id)))
        {
            // Nothing new left to give. Rather than reshuffling the same
            // tasks into an arbitrary order, repeat what was working.
            return RepeatSuccessful(candidates, recent, level, modeWire, wanted, rate, managed);
        }
        else
        {
            var recentTags = RecentTags(recent);

            chosen = candidates
                .Select((template, index) => (template, index))
                .OrderBy(pair => seen.Contains(pair.template.Id))
                .ThenBy(pair => Math.Abs(pair.template.Effort - target))

                // Among equally distant tasks, the harder one. Without this
                // an advancing batch would sit below the target as readily
                // as reach it.
                .ThenByDescending(pair => pair.template.Effort)
                .ThenBy(pair => recentTags.Contains(pair.template.Tag))
                .ThenBy(pair => pair.index)
                .Take(wanted)
                .Select(pair => pair.template)
                .ToList();
        }

        return new Adaptation(level, modeWire, direction, rate, target, managed, Batch(chosen, seen));
    }

    // The fallback: repeat the most recently successful category.
    //
    // Reached when the user has already seen every task the library holds
    // for their mode and level. The alternative is an empty batch, which
    // reads on the screen as a plan that has quietly stopped — the one
    // outcome this feature must not produce.
    //
    // The category, not the exact task: a tag they completed something in
    // recently is the most defensible thing to offer when there is nothing
    // new, and the gentlest task in that category comes first.
    private static Adaptation RepeatSuccessful(
        List<TaskTemplate> candidates,
        List<TaskCompletionRecord> recent,
        string level,
        string modeWire,
        int wanted,
        double? rate,
        int managed)
    {
        var tag = LastSuccessfulTag(recent);

        // With no successful task anywhere in the window there is no
        // category to repeat, so the batch falls back to the gentlest tasks
        // available rather than to nothing.
        var chosen = candidates
            .Select((template, index) => (template, index))
            .OrderBy(pair => pair.template.Tag == tag ? 0 : 1)
            .ThenBy(pair => pair.template.Effort)
            .ThenBy(pair => pair.index)
            .Take(wanted)
            .Select(pair => pair.template)
            .ToList();

        // Every candidate counts as seen here, whether or not this
        // particular history mentioned it: the batch is reached only when
        // the user has been given the whole library already.
        var allSeen = candidates.Select(template => template.Id).ToHashSet(StringComparer.Ordinal);

        return new Adaptation(
            level,
            modeWire,
            Directions.Repeat,
            rate,
            chosen.Min(template => template.Effort),
            managed,
            Batch(chosen, allSeen));
    }

    // Turns chosen templates into a dated batch.
    private static List<AdaptedTask> Batch(IReadOnlyList<TaskTemplate> chosen, IReadOnlySet<string> seen) =>
        [
            .. chosen.Select((template, index) => new AdaptedTask(
                template.Id,
                template.Title,
                template.Description,
                template.Tag,

                // No assessment breakdown is in play here, so the template's
                // own first dimension stands rather than a ranking with
                // nothing to rank on.
                template.Dimensions.Count > 0 ? template.Dimensions[0] : null,
                template.Effort,
                DayFor(index),
                seen.Contains(template.Id))),
        ];

    // The tail of the history the rate is measured over, still oldest first.
    private static List<TaskCompletionRecord> Recent(IReadOnlyList<TaskCompletionRecord> history) =>
        [.. history.TakeLast(HistoryWindow)];

    // The share completed, or null when there is nothing to measure.
    private static double? CompletionRate(List<TaskCompletionRecord> recent) =>
        recent.Count == 0 ? null : (double)recent.Count(record => record.Completed) / recent.Count;

    // Which way the batch moves.
    //
    // No history means no evidence either way, which is the steady band
    // rather than the reinforcing one: a new plan should offer new material,
    // not repeat tasks its owner has never been given.
    private static string Direction(double? rate)
    {
        if (rate is null)
        {
            return Directions.Steady;
        }

        if (rate >= StrongCompletion)
        {
            return Directions.Advance;
        }

        if (rate <= WeakCompletion)
        {
            return Directions.Reinforce;
        }

        return Directions.Steady;
    }

    // The hardest thing the history shows they actually completed.
    //
    // Only completions count. A task someone was given and did not do says
    // nothing about what they can manage, and counting it would let a plan
    // escalate on the strength of tasks that were never done.
    private static int ManagedEffort(List<TaskCompletionRecord> recent, IReadOnlyDictionary<string, int> efforts)
    {
        var done = recent
            .Where(record => record.Completed && record.TemplateId is not null && efforts.ContainsKey(record.TemplateId))
            .Select(record => efforts[record.TemplateId!])
            .ToList();

        return done.Count == 0 ? BaselineEffort : done.Max();
    }

    // The effort the batch aims at, clamped to the library's scale.
    private static int TargetEffort(string direction, int managed)
    {
        var target = direction switch
        {
            Directions.Advance => managed + 1,
            Directions.Reinforce => managed - 1,
            _ => managed,
        };

        return Math.Clamp(target, EffortMin, EffortMax);
    }

    // The tags of the last few tasks, whether or not they were completed.
    //
    // Not filtered to completions: a task someone ignored is still a task
    // they were just shown, and offering the same category straight back is
    // exactly what preferring variety is supposed to avoid.
    private static HashSet<string> RecentTags(List<TaskCompletionRecord> recent) =>
        recent
            .TakeLast(RecentTagWindow)
            .Where(record => record.Tag is not null)
            .Select(record => record.Tag!)
            .ToHashSet(StringComparer.Ordinal);

    // The category of the most recent task they actually completed.
    private static string? LastSuccessfulTag(List<TaskCompletionRecord> recent)
    {
        for (var index = recent.Count - 1; index >= 0; index--)
        {
            if (recent[index] is { Completed: true, Tag: { } tag })
            {
                return tag;
            }
        }

        return null;
    }

    // How many tasks this batch contains.
    private static int BatchSize(string level, int? count)
    {
        if (count is null)
        {
            return TasksPerAdaptation[level];
        }

        if (count < 1)
        {
            throw new TaskAdaptationException("A batch of fewer than one task is not an adaptation.");
        }

        return count.Value;
    }

    // Spreads the batch over the days ahead, at most MaxTasksPerDay on each.
    private static int DayFor(int index) => index / MaxTasksPerDay % BatchDays;
}

// The next batch of tasks, as TaskAdaptationLogic.Adapt chose them.
public sealed record Adaptation(
    string Level,
    string Mode,

    // Which way the batch moved, and the number that decided it. Both are
    // reported so a run can be explained afterwards from its output alone,
    // rather than by re-deriving it from the history.
    string Direction,

    // Null when there is no history to measure — a plan whose tasks are all
    // still ahead of the user. Not 0.0, which would read as "completed none
    // of them" and pull the batch down for someone who has missed nothing.
    double? CompletionRate,

    // The effort the batch was aimed at, and the hardest thing the history
    // shows they completed.
    int TargetEffort,
    int ManagedEffort,
    IReadOnlyList<AdaptedTask> Tasks);

// One task in an adapted batch.
public sealed record AdaptedTask(
    string TemplateId,
    string Title,
    string Description,
    string Tag,
    string? Dimension,
    int Effort,

    // Days from the day the batch is applied. 0 is that day.
    int DayOffset,

    // True when the user has had this task before. Not a flaw: repetition is
    // how a reinforcing batch works, and the flag exists so the backend and
    // the screen can tell a repeat from something new rather than guess.
    bool Repeated);

public sealed class TaskAdaptationException(string message) : Exception(message);
