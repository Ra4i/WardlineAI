using System.Globalization;
using WardlineAI.Api.Entities.Diary;

namespace WardlineAI.Api.Services.Diary;

public sealed record AnalyzeDiaryEntry(
    DateOnly EntryDate,
    int Mood,
    int Craving,
    bool UsedToday,
    IReadOnlyList<string> Triggers,
    IReadOnlyList<string> WhatHelped);

public sealed record AnalyzedInsight(
    string Kind,
    string Statement,
    string Strategy,

    double Strength);

public sealed record DiaryAnalysis(
    string Status,
    int EntryCount,

    int MinimumEntries,
    IReadOnlyList<AnalyzedInsight> Insights);

public static class DiaryInsightsAnalyzer
{
    public const int MinimumEntries = 7;

    public const int MaximumEntries = 200;

    public const string KindCravingDay = "craving_day_spike";
    public const string KindTrigger = "trigger_frequency";
    public const string KindMoodTrend = "mood_trend";
    public const string KindHelped = "helped_repeat";

    private static readonly string[] Kinds = [KindCravingDay, KindTrigger, KindMoodTrend, KindHelped];

    public const int MinimumEntriesPerWeekday = 3;

    public const double CravingSpikeDelta = 1.5;

    public const int MinimumTriggerCount = 3;

    public const double MinimumTriggerShare = 0.2;

    public const int MinimumEntriesPerHalf = 3;

    public const double MoodTrendDelta = 0.5;

    public const int MinimumHelpedCount = 2;

    public const int MaximumInsights = 3;

    private static readonly string[] WeekdayNames =
        ["понеделник", "вторник", "сряда", "четвъртък", "петък", "събота", "неделя"];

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

    public static DiaryAnalysis Analyze(IReadOnlyList<AnalyzeDiaryEntry> entries)
    {
        var ordered = Window(entries);

        if (ordered.Count < MinimumEntries)
        {
            return new DiaryAnalysis(DiaryInsightStatuses.NotEnoughData, ordered.Count, MinimumEntries, []);
        }

        AnalyzedInsight?[] candidates = [CravingDay(ordered), Trigger(ordered), MoodTrend(ordered), Helped(ordered)];

        var found = candidates
            .Where(insight => insight is not null)
            .Select(insight => insight!)
            .OrderByDescending(insight => insight.Strength)
            .ThenBy(insight => Array.IndexOf(Kinds, insight.Kind))
            .Take(MaximumInsights)
            .ToList();

        return new DiaryAnalysis(DiaryInsightStatuses.Ok, ordered.Count, MinimumEntries, found);
    }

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
                continue;
            }

            var others = entries
                .Where(entry => IsoWeekday(entry.EntryDate) != group.Key)
                .Select(entry => entry.Craving)
                .ToList();

            if (others.Count == 0)
            {
                continue;
            }

            var dayTypical = Median(cravings);
            var otherTypical = Median(others);
            var delta = dayTypical - otherTypical;

            if (delta < CravingSpikeDelta)
            {
                continue;
            }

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

            bestDelta - CravingSpikeDelta);
    }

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

        var strategy = TriggerStrategies.TryGetValue(tag, out var preset)
            ? preset
            : $"Забележи какво идва точно преди «{label}» и опитай да подготвиш отговора си " +
              "предварително — планирано е по-лесно, отколкото на момента.";

        return new AnalyzedInsight(
            KindTrigger,
            $"«{label}» се появява в {count} от {entries.Count} записа — най-честото, което " +
            "отбелязваш преди силно желание.",
            strategy,

            share - MinimumTriggerShare);
    }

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

            Math.Abs(delta) - MoodTrendDelta);
    }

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

            (count - MinimumHelpedCount) / (double)entries.Count);
    }

    private static List<AnalyzeDiaryEntry> Window(IReadOnlyList<AnalyzeDiaryEntry> entries)
    {
        var ordered = entries.OrderBy(entry => entry.EntryDate).ToList();

        return ordered.Count <= MaximumEntries
            ? ordered
            : ordered.GetRange(ordered.Count - MaximumEntries, MaximumEntries);
    }

    private static int IsoWeekday(DateOnly date) => ((int)date.DayOfWeek + 6) % 7;

    private static double Median(IReadOnlyList<int> values)
    {
        var sorted = values.OrderBy(value => value).ToList();
        var mid = sorted.Count / 2;

        return sorted.Count % 2 == 0
            ? (sorted[mid - 1] + sorted[mid]) / 2.0
            : sorted[mid];
    }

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

    private static string Label(Dictionary<string, int> spellings) =>
        spellings
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .First()
            .Key;

    private static string F1(double value) => value.ToString("F1", CultureInfo.InvariantCulture);
}
