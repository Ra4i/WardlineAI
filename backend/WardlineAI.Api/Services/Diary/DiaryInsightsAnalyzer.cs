using System.Globalization;
using WardlineAI.Api.Entities.Diary;

namespace WardlineAI.Api.Services.Diary;

// One diary entry, as DiaryInsightsService.WindowForAsync projects it.
//
// Multiple entries may share a date — the schema allows it deliberately,
// since a craving is an event rather than a daily average — so nothing here
// assumes one entry per day. Note is deliberately absent: it is the diary's
// free-text half, the most private thing this app stores, and nothing
// analyses it — not selecting it here is what makes that guarantee true
// rather than merely intended.
public sealed record AnalyzeDiaryEntry(
    DateOnly EntryDate,
    int Mood,
    int Craving,
    bool UsedToday,
    IReadOnlyList<string> Triggers,
    IReadOnlyList<string> WhatHelped);

// One thing DiaryInsightsAnalyzer noticed, and one thing to try about it.
//
// The strategy is not optional. An observation about someone's own worst
// days, handed over with nothing to do about it, is a burden rather than an
// insight — so a detector that cannot suggest anything does not produce one.
public sealed record AnalyzedInsight(
    // Which detector produced this — carried so a surprising statement can
    // be traced to the rule behind it, and so ties break on a fixed order
    // rather than on whichever detector happened to run last.
    string Kind,
    string Statement,
    string Strategy,

    // How far past its threshold this landed, in the units of whatever it
    // measured. Used to rank insights against each other; not stored — see
    // DiaryInsightsService.Store — since a number whose units differ per
    // detector is not something the rest of the app should rank on.
    double Strength);

public sealed record DiaryAnalysis(
    string Status,
    int EntryCount,

    // How many entries the analysis needs. Reported even when the threshold
    // has been met, so the client can say "three more days" without holding
    // its own copy of a number this backend owns.
    int MinimumEntries,
    IReadOnlyList<AnalyzedInsight> Insights);

// Reading a few weeks of diary entries back as plain sentences.
//
// Ported from ai-service's former app/insights.py + app/insight_config.py
// (TASK-015's original AI-service half): day-of-week and trend aggregation
// over mood and craving is data aggregation, not a trained model, the same
// reasoning that already moved TASK-011's scoring, TASK-012's plan
// generation and TASK-013's task adaptation out of the AI service.
//
// A pure function on purpose, the same as PlanGeneratorService.Generate and
// TaskAdaptationLogic.Adapt: no clock, no database, nothing that stops a
// unit test exercising it directly against a synthetic history.
//
// The method, in full:
//
// 1. Fewer than MinimumEntries entries and nothing is claimed at all. The
//    result says NotEnoughData and carries no insights.
// 2. Otherwise each detector runs over the whole window and returns at most
//    one insight: a weekday whose cravings run high, the trigger that keeps
//    coming back, the direction mood is moving, and the thing that has been
//    helping.
// 3. Each insight carries a strength — how far past its threshold it
//    landed — and the strongest MaximumInsights are returned, strongest
//    first.
//
// Every threshold below is named, and every detector is written the same
// way: measure, compare against one named threshold, and return nothing
// when it is not cleared. Returning nothing is a normal outcome and appears
// on screen as a diary with no pattern in it yet — which is the truth for
// most people most of the time, and a far better thing to show than an
// invented pattern.
//
// Deterministic: the same entries produce the same statements, and ties
// break on something stable — the count, then the word — rather than on
// iteration order.
public static class DiaryInsightsAnalyzer
{
    // ---------------------------------------------------------------------
    // How much diary is enough
    // ---------------------------------------------------------------------

    // Fewer entries than this and no pattern is claimed at all. A week,
    // because that is the shortest span in which a day-of-week pattern can
    // even exist — below it, every "pattern" is a description of individual
    // days.
    public const int MinimumEntries = 7;

    // The most entries one analysis reads, newest kept when there are more:
    // what someone is like now matters more than what they were like two
    // months ago, and a very long history should not turn one call into an
    // unbounded amount of work.
    public const int MaximumEntries = 200;

    // ---------------------------------------------------------------------
    // The kinds of pattern this looks for — order is the tie-break when two
    // insights land at equal strength.
    // ---------------------------------------------------------------------

    public const string KindCravingDay = "craving_day_spike";
    public const string KindTrigger = "trigger_frequency";
    public const string KindMoodTrend = "mood_trend";
    public const string KindHelped = "helped_repeat";

    private static readonly string[] Kinds = [KindCravingDay, KindTrigger, KindMoodTrend, KindHelped];

    // ---------------------------------------------------------------------
    // Day-of-week craving spikes
    // ---------------------------------------------------------------------

    // How many entries a weekday needs before it can be named. Three, so a
    // claim about Fridays rests on three Fridays — two would let one bad
    // night and one ordinary one define a day of someone's week.
    public const int MinimumEntriesPerWeekday = 3;

    // How far above the other days' typical craving that day's must run, on
    // the 0-10 craving scale. A point and a half is a difference someone
    // would notice flipping back through their own entries; lower and this
    // starts naming a day over noise. Compared as medians rather than
    // averages, because a weekday has only three to five entries behind it
    // and a mean over three is moved bodily by one bad night — see
    // CravingDay.
    public const double CravingSpikeDelta = 1.5;

    // ---------------------------------------------------------------------
    // Trigger frequency
    // ---------------------------------------------------------------------

    // How many times a trigger must appear before it is called a pattern.
    public const int MinimumTriggerCount = 3;

    // And what share of entries it must appear in, so a tag used three
    // times in sixty entries is not reported as "what keeps setting you off".
    public const double MinimumTriggerShare = 0.2;

    // ---------------------------------------------------------------------
    // Mood trends
    // ---------------------------------------------------------------------

    // The window is split in half and the halves compared; each half needs
    // at least this many entries for the comparison to mean anything.
    public const int MinimumEntriesPerHalf = 3;

    // How far the average must move, on the 1-5 mood scale, before it is a
    // trend rather than an ordinary fortnight.
    public const double MoodTrendDelta = 0.5;

    // ---------------------------------------------------------------------
    // What helped
    // ---------------------------------------------------------------------

    // How many times something must have helped before it is worth naming
    // back. Lower than the trigger threshold on purpose: telling someone the
    // wrong thing about what is hurting them is a real harm; telling them a
    // coping strategy worked twice when it worked twice is not.
    public const int MinimumHelpedCount = 2;

    // ---------------------------------------------------------------------
    // How many insights a person sees
    // ---------------------------------------------------------------------

    // At most this many, strongest first. Three, because the screen shows a
    // few plain sentences, not a report — a person handed eight observations
    // about themselves reads none of them.
    public const int MaximumInsights = 3;

    // ---------------------------------------------------------------------
    // Wording — Bulgarian, like the rest of what the app says. Plain
    // language, second person, no clinical vocabulary and no diagnosis:
    // these sentences are read by the person the diary belongs to, about
    // themselves, often on a bad day.
    // ---------------------------------------------------------------------

    // Weekday names in the "on Fridays" form, indexed the way IsoWeekday is:
    // Monday is 0.
    private static readonly string[] WeekdayNames =
        ["понеделник", "вторник", "сряда", "четвъртък", "петък", "събота", "неделя"];

    // What to try, per trigger. Keys are the preset tags the diary screen
    // offers, lowercased. A preset gets a specific suggestion because the
    // app chose that word and can stand behind advice about it; anything a
    // person typed themselves falls back to TriggerStrategyFallback —
    // inventing a coping strategy for a word never seen before is exactly
    // the kind of confident nonsense this feature must not produce.
    private static readonly IReadOnlyDictionary<string, string> TriggerStrategies =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["стрес"] =
                "Когато усетиш, че се натрупва, направи нещо с тялото за десет минути — " +
                "разходка, стълби, студена вода. По-лесно е от това да се опиташ да спреш мисълта.",
            ["самота"] =
                "Напиши на един човек, преди вечерта да е станала тежка. Не е нужно да е " +
                "разговор за употребата — стига да не си сам с нея.",
            ["скука"] =
                "Приготви си предварително какво ще правиш в празните часове. Скуката се " +
                "запълва с това, което е под ръка, затова нека е нещо друго.",
            ["компания"] =
                "Реши преди да тръгнеш докога оставаш и как се прибираш. Решението е " +
                "много по-лесно сега, отколкото на място.",
            ["конфликт"] =
                "След спор дай си половин час, преди да решиш каквото и да е. Кажи на " +
                "някого какво се е случило, вместо да го оставиш да се върти.",
            ["умора"] =
                "Умората прави желанието по-силно. Опитай да си легнеш по-рано в дните, " +
                "в които усещаш, че си на изчерпване — това е по-лесната промяна.",
            ["пари"] =
                "Когато парите са проблемът, планирай предварително седмицата — какво е " +
                "нужно и какво може да почака. Тревогата е по-малка, когато е записана.",
            ["тъга"] =
                "Кажи на един човек как се чувстваш, дори с едно изречение. Тъгата, " +
                "останала сама, се превръща в желание за употреба.",
        };

    // ---------------------------------------------------------------------
    // The method
    // ---------------------------------------------------------------------

    // Reads a batch of diary entries back as plain-language insights.
    //
    // Order does not matter: entries are sorted by date here, so a caller
    // that sends newest first and one that sends oldest first get the same
    // answer.
    //
    // Returns NotEnoughData below MinimumEntries, and an empty insight list
    // when there were enough entries but no pattern cleared its threshold.
    // The two are different facts and are reported differently.
    public static DiaryAnalysis Analyze(IReadOnlyList<AnalyzeDiaryEntry> entries)
    {
        var ordered = Window(entries);

        if (ordered.Count < MinimumEntries)
        {
            return new DiaryAnalysis(DiaryInsightStatuses.NotEnoughData, ordered.Count, MinimumEntries, []);
        }

        AnalyzedInsight?[] candidates = [CravingDay(ordered), Trigger(ordered), MoodTrend(ordered), Helped(ordered)];

        // Strongest first, ties broken on the kind's order above rather than
        // on the order the detectors happen to be listed in.
        var found = candidates
            .Where(insight => insight is not null)
            .Select(insight => insight!)
            .OrderByDescending(insight => insight.Strength)
            .ThenBy(insight => Array.IndexOf(Kinds, insight.Kind))
            .Take(MaximumInsights)
            .ToList();

        return new DiaryAnalysis(DiaryInsightStatuses.Ok, ordered.Count, MinimumEntries, found);
    }

    // ---------------------------------------------------------------------
    // The detectors
    // ---------------------------------------------------------------------

    // The weekday whose cravings run highest, if one stands out.
    //
    // Two choices here decide whether this detector tells the truth on a
    // short diary, and both are deliberate.
    //
    // It compares the day against the *other* days rather than against the
    // overall average. A day is part of its own overall average, so
    // comparing to it would understate every spike — most of all in a short
    // window, which is exactly where the claim is shakiest and should be
    // hardest to make.
    //
    // And it compares typical days, not averages. A weekday has only three
    // to five entries behind it in a month, and a mean over three is moved
    // bodily by one bad night: two ordinary Fridays and one terrible one
    // average out to a "pattern about Fridays" that is really a fact about
    // one Friday. The median says what a Friday is usually like, which is
    // what the sentence claims.
    private static AnalyzedInsight? CravingDay(IReadOnlyList<AnalyzeDiaryEntry> entries)
    {
        var byWeekday = entries
            .GroupBy(entry => IsoWeekday(entry.EntryDate))
            .OrderBy(group => group.Key);

        (double Delta, int Weekday, double DayTypical, double OtherTypical)? best = null;

        foreach (var group in byWeekday)
        {
            var cravings = group.Select(entry => entry.Craving).ToList();

            if (cravings.Count < MinimumEntriesPerWeekday)
            {
                // Not enough of that day to say anything about it.
                continue;
            }

            var others = entries
                .Where(entry => IsoWeekday(entry.EntryDate) != group.Key)
                .Select(entry => entry.Craving)
                .ToList();

            if (others.Count == 0)
            {
                // Every entry falls on one weekday, so there is nothing to
                // stand out from.
                continue;
            }

            var dayTypical = Median(cravings);
            var otherTypical = Median(others);
            var delta = dayTypical - otherTypical;

            if (delta < CravingSpikeDelta)
            {
                continue;
            }

            // Iterated ascending above, so a later weekday only wins on a
            // strictly larger delta — the earlier day in the week breaks a
            // tie.
            if (best is null || delta > best.Value.Delta)
            {
                best = (delta, group.Key, dayTypical, otherTypical);
            }
        }

        if (best is null)
        {
            return null;
        }

        var (bestDelta, weekday, dayTyp, otherTyp) = best.Value;
        var name = WeekdayNames[weekday];

        return new AnalyzedInsight(
            KindCravingDay,
            $"В {name} желанието за употреба е по-силно, отколкото през останалите дни — " +
            $"обикновено {F1(dayTyp)} от 10 срещу {F1(otherTyp)}.",
            $"Планирай {name} предварително, докато денят още е далече: уговори се с някого " +
            "или запълни вечерта с нещо, което те държи зает.",

            // Points of craving above the rest of the week, past the threshold.
            bestDelta - CravingSpikeDelta);
    }

    // The trigger that keeps coming back, if one is frequent enough.
    private static AnalyzedInsight? Trigger(IReadOnlyList<AnalyzeDiaryEntry> entries)
    {
        var counted = CountTags(entries.Select(entry => entry.Triggers));

        if (counted.Count == 0)
        {
            return null;
        }

        var (tag, count, label) = counted[0];
        var share = (double)count / entries.Count;

        if (count < MinimumTriggerCount || share < MinimumTriggerShare)
        {
            return null;
        }

        // A preset tag gets advice written for it; anything a person typed
        // themselves gets the generic line. Making something up for a word
        // never seen before is the failure mode this whole feature guards
        // against.
        var strategy = TriggerStrategies.TryGetValue(tag, out var preset)
            ? preset
            : $"Забележи какво идва точно преди «{label}» и опитай да подготвиш отговора си " +
              "предварително — планирано е по-лесно, отколкото на момента.";

        return new AnalyzedInsight(
            KindTrigger,
            $"«{label}» се появява в {count} от {entries.Count} записа — най-честото, което " +
            "отбелязваш преди силно желание.",
            strategy,

            // How much of the window it accounts for, past the threshold.
            share - MinimumTriggerShare);
    }

    // Which way mood has moved across the window, if it has moved.
    //
    // The window is halved by position rather than by date: entries are
    // already in date order, and splitting on the midpoint keeps both
    // halves the same size even when someone wrote three entries one day
    // and none the next.
    private static AnalyzedInsight? MoodTrend(IReadOnlyList<AnalyzeDiaryEntry> entries)
    {
        var midpoint = entries.Count / 2;
        var earlier = entries.Take(midpoint).ToList();
        var recent = entries.Skip(midpoint).ToList();

        if (earlier.Count < MinimumEntriesPerHalf || recent.Count < MinimumEntriesPerHalf)
        {
            return null;
        }

        var earlierAverage = earlier.Average(entry => entry.Mood);
        var recentAverage = recent.Average(entry => entry.Mood);
        var delta = recentAverage - earlierAverage;

        if (Math.Abs(delta) < MoodTrendDelta)
        {
            return null;
        }

        var rising = delta > 0;

        var statement = rising
            ? $"Настроението ти се подобрява — средно {F1(recentAverage)} от 5 през последните " +
              $"дни срещу {F1(earlierAverage)} по-рано."
            : $"Настроението ти спада — средно {F1(recentAverage)} от 5 през последните дни " +
              $"срещу {F1(earlierAverage)} по-рано.";

        var strategy = rising
            ? "Виж кои са дните, в които е било най-добре, и какво е било различно в тях. " +
              "Това, което работи за теб, вече е в дневника ти."
            : "Тежък период не значи, че си се върнал в началото. Кажи на един човек как си " +
              "и намали за малко това, което искаш от себе си.";

        return new AnalyzedInsight(
            KindMoodTrend,
            statement,
            strategy,

            // Points of mood moved, past the threshold.
            Math.Abs(delta) - MoodTrendDelta);
    }

    // The thing that has been helping, if anything has more than once.
    private static AnalyzedInsight? Helped(IReadOnlyList<AnalyzeDiaryEntry> entries)
    {
        var counted = CountTags(entries.Select(entry => entry.WhatHelped));

        if (counted.Count == 0)
        {
            return null;
        }

        var (_, count, label) = counted[0];

        if (count < MinimumHelpedCount)
        {
            return null;
        }

        return new AnalyzedInsight(
            KindHelped,
            $"«{label}» ти е помагало {count} пъти — това е стратегията, която работи за теб.",
            "Опитай да я включиш и в дните, в които не ти изглежда нужна. Най-полезна е, " +
            "преди желанието да е станало силно.",

            // Deliberately the weakest of the four at equal evidence: it is
            // ranked below the problems it sits beside, so a window holding
            // both a spike and a working strategy leads with the spike.
            // Kept in the list though — a diary read back as nothing but
            // bad news is one people stop writing.
            (count - MinimumHelpedCount) / (double)entries.Count);
    }

    // ---------------------------------------------------------------------
    // Shared helpers
    // ---------------------------------------------------------------------

    // The entries the analysis reads, oldest first.
    //
    // Sorted here rather than trusted from the caller, so the halves the
    // mood trend compares are actually earlier and later. Order-preserving
    // among equal keys (LINQ's OrderBy is a stable sort), so several entries
    // on one day keep the order they arrived in.
    //
    // Trimmed to the newest MaximumEntries: what someone is like now matters
    // more than what they were like two months ago, and a caller that sends
    // a year of history should not turn one call into a year of work.
    private static List<AnalyzeDiaryEntry> Window(IReadOnlyList<AnalyzeDiaryEntry> entries)
    {
        var ordered = entries.OrderBy(entry => entry.EntryDate).ToList();

        return ordered.Count <= MaximumEntries
            ? ordered
            : ordered.GetRange(ordered.Count - MaximumEntries, MaximumEntries);
    }

    // Monday=0 .. Sunday=6, matching Python's date.weekday() — .NET's own
    // DayOfWeek runs Sunday=0 .. Saturday=6, so it is remapped here rather
    // than anywhere a weekday index is compared or displayed.
    private static int IsoWeekday(DateOnly date) => ((int)date.DayOfWeek + 6) % 7;

    // The middle value of a list of whole numbers — the two middle values
    // averaged when the count is even, matching Python's statistics.median.
    // .NET has no built-in median; this is the one place it is needed.
    private static double Median(IReadOnlyList<int> values)
    {
        var sorted = values.OrderBy(value => value).ToList();
        var mid = sorted.Count / 2;

        return sorted.Count % 2 == 0
            ? (sorted[mid - 1] + sorted[mid]) / 2.0
            : sorted[mid];
    }

    // Tags by how many entries they appear in, most frequent first.
    //
    // Counted case-insensitively, because "Стрес" and "стрес" are the same
    // fact about a week — the same rule DiaryTags applies when it
    // deduplicates within one entry. The label returned is the spelling the
    // person used most often, since the words on the screen should be
    // theirs.
    //
    // Counted once per entry: a tag repeated within a single entry cannot
    // happen through the client, and if it ever did it would inflate one
    // day into a pattern.
    //
    // Ties break on the count and then on the tag itself, so two equally
    // common triggers always resolve the same way rather than on iteration
    // order.
    private static List<(string Key, int Count, string Label)> CountTags(
        IEnumerable<IReadOnlyList<string>> perEntry)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var spellings = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);

        foreach (var tags in perEntry)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (var tag in tags)
            {
                var cleaned = tag.Trim();

                if (cleaned.Length == 0)
                {
                    continue;
                }

                var key = cleaned.ToLowerInvariant();

                if (!spellings.TryGetValue(key, out var spellingCounts))
                {
                    spellingCounts = new Dictionary<string, int>(StringComparer.Ordinal);
                    spellings[key] = spellingCounts;
                }

                spellingCounts[cleaned] = spellingCounts.GetValueOrDefault(cleaned) + 1;

                if (!seen.Add(key))
                {
                    continue;
                }

                counts[key] = counts.GetValueOrDefault(key) + 1;
            }
        }

        return
        [
            .. counts
                .OrderByDescending(pair => pair.Value)
                .ThenBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => (pair.Key, pair.Value, Label(spellings[pair.Key]))),
        ];
    }

    // The spelling someone used most often, ties broken alphabetically.
    private static string Label(Dictionary<string, int> spellings) =>
        spellings
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .First()
            .Key;

    private static string F1(double value) => value.ToString("F1", CultureInfo.InvariantCulture);
}
