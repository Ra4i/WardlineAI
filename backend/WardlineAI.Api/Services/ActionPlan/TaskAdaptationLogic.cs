namespace WardlineAI.Api.Services.ActionPlan;

public sealed record TaskCompletionRecord(bool Completed, string? TemplateId, string? Tag);

public static class TaskAdaptationLogic
{
    // How many of the most recent task outcomes drive adaptation.
    public const int HistoryWindow = 14;

    public const int RecentTagWindow = 5;

    // At or above this completion rate the next batch steps up in effort;
    // at or below WeakCompletion it steps down and leans on what worked.
    public const double StrongCompletion = 0.7;

    public const double WeakCompletion = 0.4;

    public static class Directions
    {
        public const string Advance = "advance";

        public const string Steady = "steady";

        public const string Reinforce = "reinforce";

        public const string Repeat = "repeat";
    }

    public static readonly IReadOnlyDictionary<string, int> TasksPerAdaptation =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            [RiskLevels.Low] = 2,
            [RiskLevels.Moderate] = 3,
            [RiskLevels.High] = 2,
        };

    // Tasks are spread over BatchDays so a batch never lands all at once.
    public const int MaxTasksPerDay = 1;

    public const int BatchDays = 3;

    public const int EffortGentle = 1;
    public const int EffortSteady = 2;
    public const int EffortStretch = 3;

    public const int EffortMin = EffortGentle;
    public const int EffortMax = EffortStretch;

    // With no completed tasks to learn from, start gentle.
    public const int BaselineEffort = EffortMin;

    private static readonly IReadOnlyList<string> AllLevels = RiskLevels.Scored;

    internal sealed record TaskTemplate(
        string Id,
        string Title,
        string Description,
        string Tag,
        IReadOnlyList<string> Dimensions,
        IReadOnlyList<string> Levels,
        IReadOnlyList<string> Modes,
        int Effort);

    internal static readonly IReadOnlyList<TaskTemplate> TaskTemplates =
    [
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

        // Templates are filtered by both mode and level, so each persona only
        // sees tasks written for it.
        var modeWire = UserModes.ToWire(mode);

        var recent = Recent(history);

        var candidates = TaskTemplates
            .Where(template =>
                template.Modes.Contains(modeWire, StringComparer.Ordinal)
                && template.Levels.Contains(level, StringComparer.Ordinal))
            .ToList();

        if (candidates.Count == 0)
        {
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

        // Struggling: prefer tasks at or below what the user has managed, then
        // ones they finished before or whose tag has worked for them.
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
        // Everything has been offered already, so repeat rather than invent.
        else if (candidates.All(template => seen.Contains(template.Id)))
        {
            return RepeatSuccessful(candidates, recent, level, modeWire, wanted, rate, managed);
        }
        else
        {
            var recentTags = RecentTags(recent);

            chosen = candidates
                .Select((template, index) => (template, index))
                .OrderBy(pair => seen.Contains(pair.template.Id))
                .ThenBy(pair => Math.Abs(pair.template.Effort - target))
                .ThenByDescending(pair => pair.template.Effort)
                .ThenBy(pair => recentTags.Contains(pair.template.Tag))
                .ThenBy(pair => pair.index)
                .Take(wanted)
                .Select(pair => pair.template)
                .ToList();
        }

        return new Adaptation(level, modeWire, direction, rate, target, managed, Batch(chosen, seen));
    }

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

        var chosen = candidates
            .Select((template, index) => (template, index))
            .OrderBy(pair => pair.template.Tag == tag ? 0 : 1)
            .ThenBy(pair => pair.template.Effort)
            .ThenBy(pair => pair.index)
            .Take(wanted)
            .Select(pair => pair.template)
            .ToList();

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

    private static List<AdaptedTask> Batch(IReadOnlyList<TaskTemplate> chosen, IReadOnlySet<string> seen) =>
        [
            .. chosen.Select((template, index) => new AdaptedTask(
                template.Id,
                template.Title,
                template.Description,
                template.Tag,
                template.Dimensions.Count > 0 ? template.Dimensions[0] : null,
                template.Effort,
                DayFor(index),
                seen.Contains(template.Id))),
        ];

    private static List<TaskCompletionRecord> Recent(IReadOnlyList<TaskCompletionRecord> history) =>
        [.. history.TakeLast(HistoryWindow)];

    private static double? CompletionRate(List<TaskCompletionRecord> recent) =>
        recent.Count == 0 ? null : (double)recent.Count(record => record.Completed) / recent.Count;

    // No history is treated as steady, not as failure.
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

    private static int ManagedEffort(List<TaskCompletionRecord> recent, IReadOnlyDictionary<string, int> efforts)
    {
        var done = recent
            .Where(record => record.Completed && record.TemplateId is not null && efforts.ContainsKey(record.TemplateId))
            .Select(record => efforts[record.TemplateId!])
            .ToList();

        return done.Count == 0 ? BaselineEffort : done.Max();
    }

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

    private static HashSet<string> RecentTags(List<TaskCompletionRecord> recent) =>
        recent
            .TakeLast(RecentTagWindow)
            .Where(record => record.Tag is not null)
            .Select(record => record.Tag!)
            .ToHashSet(StringComparer.Ordinal);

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

    private static int DayFor(int index) => index / MaxTasksPerDay % BatchDays;
}

public sealed record Adaptation(
    string Level,
    string Mode,
    string Direction,
    double? CompletionRate,
    int TargetEffort,
    int ManagedEffort,
    IReadOnlyList<AdaptedTask> Tasks);

public sealed record AdaptedTask(
    string TemplateId,
    string Title,
    string Description,
    string Tag,
    string? Dimension,
    int Effort,
    int DayOffset,
    bool Repeated);

public sealed class TaskAdaptationException(string message) : Exception(message);
