namespace WardlineAI.Api.Services.ActionPlan;

public sealed class PlanGeneratorService
{
    public const int PlanDays = 7;

    public static readonly IReadOnlyDictionary<string, int> TasksPerLevel =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [RiskLevels.Low] = 4,
            [RiskLevels.Moderate] = 6,
            [RiskLevels.High] = 5,
        };

    public const int MaxTasksPerDay = 1;

    public const double DimensionMatchWeight = 10.0;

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

    private static readonly IReadOnlyList<string> AllLevels = RiskLevels.Scored;

    internal sealed record TaskTemplate(
        string Id,
        string Title,
        string Description,
        string Tag,
        IReadOnlyList<string> Dimensions,
        IReadOnlyList<string> Levels,
        IReadOnlyList<string> Modes,
        bool Essential = false);

    internal static readonly IReadOnlyList<TaskTemplate> TaskTemplates =
    [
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
            throw new PlanGenerationException(
                $"No task templates exist for mode '{modeWire}' at level '{level}'.");
        }

        var wanted = TasksPerLevel[level];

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

    private static double MatchScore(TaskTemplate template, IReadOnlyDictionary<string, double> ratios)
    {
        if (template.Dimensions.Count == 0)
        {
            return 0.0;
        }

        return DimensionMatchWeight
            * template.Dimensions.Max(dimension => ratios.GetValueOrDefault(dimension, 0.0));
    }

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

    private static int DayFor(int index) => index / MaxTasksPerDay % PlanDays;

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
