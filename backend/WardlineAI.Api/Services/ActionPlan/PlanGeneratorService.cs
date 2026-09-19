namespace WardlineAI.Api.Services.ActionPlan;

// The task template library, and the one place initial plan generation is
// tuned.
//
// Ported from the Python AI service's former app/plan_templates.py and
// app/planning.py (TASK-012): the task templates themselves, how many tasks
// each risk level gets, how long a plan runs, what it is called, and the
// ranking that turns a risk level, a mode and a scoring breakdown into a
// week of concrete tasks. It moved here because it was never AI — a
// deterministic template library and a documented ranking are business
// logic this backend owns directly, the same reasoning TASK-011's
// ScoringService and TASK-037's risk prediction already followed out of the
// AI service.
//
// The Python AI service keeps its own, separate copy of the templates
// relevant to /adapt-tasks (see ai-service/app/plan_templates.py's own
// docstring) — growing an existing plan by completion history is a
// genuinely different selection problem from ranking an initial one, still
// that service's job, and the two copies are independently maintained from
// here on, the same relationship FallbackPlan.cs's tasks used to have with
// the AI service's library before this task removed the need for a
// fallback entirely.
//
// The tone is fixed and deliberate. Every title is a thing a person could do
// today, phrased the way a friend would say it — not a clinical instruction
// and never a diagnosis. "Върви пеша една спирка по-рано" is a task. "Reduce
// substance dependency" is not. Templates are written in Bulgarian because
// that is what the app speaks.
public sealed class PlanGeneratorService
{
    // ---------------------------------------------------------------------
    // How big a plan is
    // ---------------------------------------------------------------------

    // Roughly one week.
    public const int PlanDays = 7;

    // How many tasks each level gets.
    //
    // More risk does not mean a longer list. A person at high risk has the
    // least capacity for a wall of homework, so the difference between
    // levels is what the tasks are, not how many there are — with one extra
    // at moderate, where someone has both the room and the reason to build
    // a routine.
    public static readonly IReadOnlyDictionary<string, int> TasksPerLevel =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [RiskLevels.Low] = 4,
            [RiskLevels.Moderate] = 6,
            [RiskLevels.High] = 5,
        };

    // At most this many tasks land on any one day, so a plan never opens
    // with five things due today.
    public const int MaxTasksPerDay = 1;

    // How strongly a dimension the assessment flagged pulls a task into the
    // plan. Higher means plans track the answers more closely; 0 would make
    // every plan for a given level and mode identical.
    public const double DimensionMatchWeight = 10.0;

    // ---------------------------------------------------------------------
    // What a task is about
    // ---------------------------------------------------------------------

    public static class Tags
    {
        public const string Connection = "connection";
        public const string Routine = "routine";
        public const string Body = "body";
        public const string Reflection = "reflection";
        public const string Environment = "environment";
        public const string Support = "support";
        public const string Learning = "learning";

        public static IReadOnlyList<string> All { get; } =
            [Connection, Routine, Body, Reflection, Environment, Support, Learning];
    }

    // ---------------------------------------------------------------------
    // What a plan is called
    // ---------------------------------------------------------------------

    public static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> PlanTitles =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            [UserModes.Problem] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [RiskLevels.Low] = "Първата крачка: да задържим доброто",
                [RiskLevels.Moderate] = "Първата крачка: седмица с малки промени",
                [RiskLevels.High] = "Първата крачка: не си сам в това",
            },
            [UserModes.Parent] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [RiskLevels.Low] = "Първата крачка: да останем близо",
                [RiskLevels.Moderate] = "Първата крачка: седмица на разговори",
                [RiskLevels.High] = "Първата крачка: подкрепа и помощ",
            },
            [UserModes.Friend] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [RiskLevels.Low] = "Първата крачка: да бъдеш до него",
                [RiskLevels.Moderate] = "Първата крачка: седмица на подкрепа",
                [RiskLevels.High] = "Първата крачка: как да помогнеш наистина",
            },
        };

    // ---------------------------------------------------------------------
    // The library
    // ---------------------------------------------------------------------

    private static readonly IReadOnlyList<string> AllLevels = RiskLevels.Scored;

    // One concrete action a plan can contain.
    //
    // Dimensions are the risk dimensions this task speaks to — used to pull
    // tasks toward what the assessment actually flagged; a task with none is
    // generally useful. Levels and modes are both filters, not preferences:
    // a task not listed for a mode is never shown in it. Essential means
    // always in the plan, whatever the answers said — see Essential's own
    // use in Generate below for why.
    //
    // internal rather than private: PlanGeneratorServiceTests reads the raw
    // library directly for the tests that are about the library's own
    // integrity (every id unique, every template reachable, every dimension
    // real) rather than about what Generate does with it — the same
    // distinction test_planning.py's own "The library itself" section drew
    // in the Python original, where nothing was private to begin with.
    internal sealed record TaskTemplate(
        string Id,
        string Title,
        string Description,
        string Tag,
        IReadOnlyList<string> Dimensions,
        IReadOnlyList<string> Levels,
        IReadOnlyList<string> Modes,
        bool Essential = false);

    // Order matters only as a deterministic tie-break between tasks that
    // score equally, so a plan never changes between two identical requests.
    internal static readonly IReadOnlyList<TaskTemplate> TaskTemplates =
    [
        // ---- Mode: problem — the young person themselves -----------------
        new TaskTemplate(
            "talk-to-one-person",
            "Говори с един човек днес",
            "Само един. Може да е приятел, брат, сестра или учител — за каквото и да е.",
            Tags.Connection,
            [RiskDimensions.SocialContacts, RiskDimensions.DepressiveSymptoms],
            AllLevels,
            [UserModes.Problem]),
        new TaskTemplate(
            "change-your-route",
            "Смени маршрута си днес",
            "Върви по друга улица до вкъщи. Дори една спирка по-рано върши работа.",
            Tags.Environment,
            [RiskDimensions.SubstanceUseFrequency],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Problem]),
        new TaskTemplate(
            "avoid-one-place",
            "Избягай от едно място тази седмица",
            "Помисли къде най-често се случва. Този път мини покрай него.",
            Tags.Environment,
            [RiskDimensions.SubstanceUseFrequency, RiskDimensions.SocialContacts],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Problem]),
        new TaskTemplate(
            "move-20-minutes",
            "Раздвижи се 20 минути",
            "Ходене, колело, каквото ти е под ръка. Броят се и 20 минути пеша.",
            Tags.Body,
            [RiskDimensions.MentalState, RiskDimensions.DepressiveSymptoms],
            AllLevels,
            [UserModes.Problem]),
        new TaskTemplate(
            "write-three-lines",
            "Запиши три реда в дневника",
            "Как мина денят. Три реда стигат — никой друг няма да ги чете.",
            Tags.Reflection,
            [RiskDimensions.MentalState, RiskDimensions.DepressiveSymptoms],
            AllLevels,
            [UserModes.Problem]),
        new TaskTemplate(
            "one-hour-earlier",
            "Легни един час по-рано тази вечер",
            "Телефонът остава в другата стая. Утрото е различно, когато си спал.",
            Tags.Routine,
            [RiskDimensions.MentalState, RiskDimensions.SchoolProblems],
            AllLevels,
            [UserModes.Problem]),
        new TaskTemplate(
            "one-school-task",
            "Свърши едно училищно задължение",
            "Най-малкото, което си отлагал. Едно е достатъчно за днес.",
            Tags.Routine,
            [RiskDimensions.SchoolProblems],
            [RiskLevels.Low, RiskLevels.Moderate],
            [UserModes.Problem]),
        new TaskTemplate(
            "eat-with-family",
            "Яж веднъж заедно със семейството",
            "Едно ядене на масата, без телефони. Не е нужно да се говори за нищо тежко.",
            Tags.Connection,
            [RiskDimensions.FamilyEnvironment],
            [RiskLevels.Low, RiskLevels.Moderate],
            [UserModes.Problem]),
        new TaskTemplate(
            "tell-one-adult",
            "Кажи на един възрастен, на когото вярваш",
            "Родител, роднина, учител, треньор. Не е нужно да казваш всичко наведнъж.",
            Tags.Support,
            [RiskDimensions.FamilyEnvironment, RiskDimensions.DepressiveSymptoms],
            [RiskLevels.High],
            [UserModes.Problem],
            Essential: true),
        new TaskTemplate(
            "save-a-helpline",
            "Запиши си един телефон за помощ",
            "Запази го в телефона си днес, за да го има, когато потрябва.",
            Tags.Support,
            [RiskDimensions.DepressiveSymptoms, RiskDimensions.MentalState],
            [RiskLevels.High],
            [UserModes.Problem],
            Essential: true),
        new TaskTemplate(
            "plan-one-evening",
            "Планирай едно вечерно занимание",
            "Нещо, което правиш вместо. Филм, тренировка, разходка — реши го предварително.",
            Tags.Routine,
            [RiskDimensions.SubstanceUseFrequency, RiskDimensions.SocialContacts],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Problem]),
        new TaskTemplate(
            "read-one-article",
            "Прочети един кратък материал",
            "Пет минути четене в раздел Обучение. Само едно нещо, което не си знаел.",
            Tags.Learning,
            [],
            [RiskLevels.Low],
            [UserModes.Problem]),
        new TaskTemplate(
            "keep-what-works",
            "Запиши какво ти помага",
            "Едно нещо, което вече ти действа добре. Ще ти трябва в по-тежък ден.",
            Tags.Reflection,
            [],
            [RiskLevels.Low],
            [UserModes.Problem]),

        // ---- Mode: parent --------------------------------------------------
        new TaskTemplate(
            "parent-ask-open-question",
            "Задай един отворен въпрос",
            "Не \"взимаш ли\", а \"как беше днес\". Изслушай отговора докрай.",
            Tags.Connection,
            [RiskDimensions.FamilyEnvironment],
            AllLevels,
            [UserModes.Parent]),
        new TaskTemplate(
            "parent-eat-together",
            "Организирай едно ядене заедно",
            "Без телефони и без разпит. Присъствието върши повече от въпросите.",
            Tags.Routine,
            [RiskDimensions.FamilyEnvironment],
            AllLevels,
            [UserModes.Parent]),
        new TaskTemplate(
            "parent-listen-without-fixing",
            "Изслушай веднъж, без да поправяш",
            "Този път без съвет и без реакция. Само чуй какво казва.",
            Tags.Connection,
            [RiskDimensions.FamilyEnvironment, RiskDimensions.MentalState],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Parent]),
        new TaskTemplate(
            "parent-learn-signs",
            "Прочети за признаците",
            "Пет минути в раздел Обучение — какво е тревожно и какво е нормално за възрастта.",
            Tags.Learning,
            [],
            AllLevels,
            [UserModes.Parent]),
        new TaskTemplate(
            "parent-talk-to-school",
            "Свържи се с класния ръководител",
            "Един разговор за това как е в училище. Без обвинения, само информация.",
            Tags.Support,
            [RiskDimensions.SchoolProblems],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Parent]),
        new TaskTemplate(
            "parent-contact-specialist",
            "Потърси специалист тази седмица",
            "Психолог или консултант. Обаждането е достатъчно за първа стъпка.",
            Tags.Support,
            [RiskDimensions.DepressiveSymptoms, RiskDimensions.MentalState],
            [RiskLevels.High],
            [UserModes.Parent],
            Essential: true),
        new TaskTemplate(
            "parent-take-care-of-yourself",
            "Отдели един час за себе си",
            "Не можеш да помагаш от празно. Един час, който е само твой.",
            Tags.Body,
            [],
            AllLevels,
            [UserModes.Parent]),
        new TaskTemplate(
            "parent-agree-one-rule",
            "Договорете едно правило заедно",
            "Едно, което и двамата приемате. Заедно означава и той да каже нещо.",
            Tags.Routine,
            [RiskDimensions.FamilyEnvironment, RiskDimensions.SubstanceUseFrequency],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Parent]),
        new TaskTemplate(
            "parent-note-what-changed",
            "Запиши какво се промени",
            "Едно нещо, което забелязваш тази седмица — добро или тревожно.",
            Tags.Reflection,
            [],
            [RiskLevels.Low, RiskLevels.Moderate],
            [UserModes.Parent]),
        new TaskTemplate(
            "parent-know-the-friends",
            "Опознай един от приятелите му",
            "Кой е, откъде се знаят. Без проверка — просто интерес.",
            Tags.Connection,
            [RiskDimensions.SocialContacts],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Parent]),

        // ---- Mode: friend ----------------------------------------------------
        new TaskTemplate(
            "friend-check-in",
            "Пиши му днес",
            "Едно съобщение. \"Как си?\" е достатъчно начало.",
            Tags.Connection,
            [RiskDimensions.SocialContacts, RiskDimensions.DepressiveSymptoms],
            AllLevels,
            [UserModes.Friend]),
        new TaskTemplate(
            "friend-do-something-together",
            "Направете нещо заедно тази седмица",
            "Каквото правехте и преди. Не е нужно да е разговор за проблема.",
            Tags.Routine,
            [RiskDimensions.SocialContacts, RiskDimensions.SubstanceUseFrequency],
            AllLevels,
            [UserModes.Friend]),
        new TaskTemplate(
            "friend-listen-without-judging",
            "Изслушай без да съдиш",
            "Без съвети и без лекции. Просто остани, докато говори.",
            Tags.Connection,
            [RiskDimensions.MentalState, RiskDimensions.DepressiveSymptoms],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Friend]),
        new TaskTemplate(
            "friend-learn-what-helps",
            "Прочети какво помага и какво не",
            "Пет минути в раздел Обучение. Някои неща с добро намерение вредят.",
            Tags.Learning,
            [],
            AllLevels,
            [UserModes.Friend]),
        new TaskTemplate(
            "friend-tell-an-adult",
            "Кажи на един възрастен",
            "Това не е предателство. Има неща, които не се носят от един приятел.",
            Tags.Support,
            [RiskDimensions.DepressiveSymptoms, RiskDimensions.MentalState],
            [RiskLevels.High],
            [UserModes.Friend],
            Essential: true),
        new TaskTemplate(
            "friend-save-a-helpline",
            "Запиши си телефон за помощ",
            "За да го имаш подръка, ако някой ден потрябва бързо.",
            Tags.Support,
            [RiskDimensions.DepressiveSymptoms],
            [RiskLevels.High],
            [UserModes.Friend]),
        new TaskTemplate(
            "friend-invite-somewhere-else",
            "Предложи друго място",
            "Там, където обикновено се събирате, невинаги помага. Предложи алтернатива.",
            Tags.Environment,
            [RiskDimensions.SubstanceUseFrequency, RiskDimensions.SocialContacts],
            [RiskLevels.Moderate, RiskLevels.High],
            [UserModes.Friend]),
        new TaskTemplate(
            "friend-take-care-of-yourself",
            "Провери и себе си",
            "Да подкрепяш някого е тежко. Един час този уикенд е за теб.",
            Tags.Body,
            [],
            AllLevels,
            [UserModes.Friend]),
        new TaskTemplate(
            "friend-note-what-you-noticed",
            "Запиши какво забеляза",
            "Едно нещо, което ти е направило впечатление тази седмица.",
            Tags.Reflection,
            [],
            [RiskLevels.Low, RiskLevels.Moderate],
            [UserModes.Friend]),
    ];

    // ---------------------------------------------------------------------
    // Selection
    // ---------------------------------------------------------------------

    // Builds a plan for a scored assessment.
    //
    // The method, in full:
    //
    // 1. Templates are filtered to those written for the user's mode and
    //    appropriate to their risk level. A parent is never shown a task
    //    written for the young person, and a low-risk plan never contains a
    //    crisis task.
    // 2. Tasks marked essential for that level are taken first, whatever
    //    the answers said — at high risk the help-seeking tasks belong in
    //    the plan even when the score was driven entirely by something
    //    else.
    // 3. The remaining places are filled by how well a template matches
    //    what the assessment actually flagged: a task addressing a
    //    dimension the user answered badly on ranks above one that does
    //    not.
    // 4. The configured number of tasks for that level is taken in that
    //    order.
    // 5. They are spread across the days of the plan, one per day, so the
    //    list opens with a single thing to do today rather than a week of
    //    homework.
    //
    // Deterministic throughout: the same assessment produces the same plan,
    // and ties are broken by the library's own order rather than by
    // anything that varies between calls.
    //
    // ``breakdown`` maps a dimension to its ScoringService ratio — optional,
    // since a plan can still be built from the level and mode alone, just
    // without the personalisation that pulls tasks toward what the user
    // actually reported.
    //
    // Raises PlanGenerationException for a level this method does not plan
    // for. ``mode`` cannot be invalid — it is a UserMode, not a string — so
    // there is no equivalent check for it. Both RiskAssessmentController and
    // ActionPlansController only ever call this with a level already
    // confirmed scored, so reaching that exception is a bug in this
    // library's coverage, not a request this backend failed to validate;
    // there is no fallback to catch it with any more, only a log.
    public GeneratedPlan Generate(
        string level, UserMode mode, IReadOnlyDictionary<string, RiskScoreDimension>? breakdown = null)
    {
        if (!RiskLevels.Scored.Contains(level, StringComparer.Ordinal))
        {
            throw new PlanGenerationException($"'{level}' is not a risk level this service plans for.");
        }

        var modeWire = UserModes.ToWire(mode);
        var ratios = RatiosFrom(breakdown);

        var candidates = TaskTemplates
            .Where(template =>
                template.Modes.Contains(modeWire, StringComparer.Ordinal)
                && template.Levels.Contains(level, StringComparer.Ordinal))
            .ToList();

        if (candidates.Count == 0)
        {
            // Unreachable with the library as written — every mode/level pair
            // is covered, and PlanGeneratorServiceTests pins that for all of
            // them. Reaching this is a library bug, not an external failure.
            throw new PlanGenerationException(
                $"No task templates exist for mode '{modeWire}' at level '{level}'.");
        }

        var wanted = TasksPerLevel[level];

        // Essential first, then by match, then by the library's own order.
        // Select's index overload supplies the tie-break so equally-ranked
        // tasks keep a stable, documented order instead of whatever the sort
        // happens to do.
        var chosen = candidates
            .Select((template, index) => (template, index))
            .OrderBy(pair => pair.template.Essential ? 0 : 1)
            .ThenByDescending(pair => MatchScore(pair.template, ratios))
            .ThenBy(pair => pair.index)
            .Take(wanted)
            .Select(pair => pair.template)
            .ToList();

        return new GeneratedPlan(
            PlanTitles[modeWire][level],
            level,
            modeWire,
            PlanDays,
            [
                .. chosen.Select((template, index) => new GeneratedPlanTask(
                    template.Id,
                    template.Title,
                    template.Description,
                    template.Tag,
                    LeadingDimension(template, ratios),
                    DayFor(index))),
            ]);
    }

    // How well a task answers what the assessment flagged.
    //
    // A task addressing a dimension the user answered badly on scores high;
    // one addressing a dimension they are fine on scores near zero. Tasks
    // tied to no dimension score zero and act as the general-purpose filler
    // that rounds a plan out — which is why they sit at the end of the
    // ranking rather than being excluded.
    private static double MatchScore(TaskTemplate template, IReadOnlyDictionary<string, double> ratios)
    {
        if (template.Dimensions.Count == 0)
        {
            return 0.0;
        }

        return DimensionMatchWeight
            * template.Dimensions.Max(dimension => ratios.GetValueOrDefault(dimension, 0.0));
    }

    // The dimension that earned this task its place, for the plan's own
    // record. Highest ratio wins; with no breakdown at all every candidate
    // ties at zero, so the template's first listed dimension stands — the
    // field is never silently empty. OrderByDescending is a stable sort, so
    // a tie resolves to the first dimension in the template's own order,
    // matching that fallback exactly.
    private static string? LeadingDimension(TaskTemplate template, IReadOnlyDictionary<string, double> ratios)
    {
        if (template.Dimensions.Count == 0)
        {
            return null;
        }

        return template.Dimensions
            .OrderByDescending(dimension => ratios.GetValueOrDefault(dimension, 0.0))
            .First();
    }

    // Spreads tasks over the plan's days, at most MaxTasksPerDay on each.
    private static int DayFor(int index) => index / MaxTasksPerDay % PlanDays;

    // The usable ratios out of a scoring breakdown — an unanswered dimension
    // (Ratio is null) contributes nothing rather than reading as a ratio of
    // zero, which would rank tasks as though the user had answered "never".
    // A key naming something other than a real dimension is harmless here
    // without being filtered out: MatchScore and LeadingDimension only ever
    // look a ratio up by a template's own declared dimensions, so an unknown
    // key just sits unread.
    private static IReadOnlyDictionary<string, double> RatiosFrom(
        IReadOnlyDictionary<string, RiskScoreDimension>? breakdown)
    {
        if (breakdown is null)
        {
            return new Dictionary<string, double>(StringComparer.Ordinal);
        }

        return breakdown
            .Where(pair => pair.Value.Ratio is not null)
            .ToDictionary(
                pair => pair.Key,
                pair => Math.Clamp(pair.Value.Ratio!.Value, 0.0, 1.0),
                StringComparer.Ordinal);
    }
}

public sealed class PlanGenerationException(string message) : Exception(message);
