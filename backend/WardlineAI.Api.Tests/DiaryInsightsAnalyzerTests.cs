using WardlineAI.Api.Services.Diary;

namespace WardlineAI.Api.Tests;

public class DiaryInsightsAnalyzerTests
{
    private static readonly DateOnly Start = new(2026, 3, 2);

    private static AnalyzeDiaryEntry Entry(
        int day,
        int mood = 3,
        int craving = 3,
        bool used = false,
        IReadOnlyList<string>? triggers = null,
        IReadOnlyList<string>? helped = null) =>
        new(Start.AddDays(day), mood, craving, used, triggers ?? [], helped ?? []);

    private static List<AnalyzeDiaryEntry> ThreeWeeks(int mood = 3, int craving = 3) =>
        [.. Enumerable.Range(0, 21).Select(day => Entry(day, mood, craving))];

    private static List<AnalyzeDiaryEntry> FridayHistory()
    {
        var ordinary = new Dictionary<DayOfWeek, int>
        {
            [DayOfWeek.Monday] = 3,
            [DayOfWeek.Tuesday] = 2,
            [DayOfWeek.Wednesday] = 3,
            [DayOfWeek.Thursday] = 4,
            [DayOfWeek.Saturday] = 3,
            [DayOfWeek.Sunday] = 2,
        };

        return
        [
            .. Enumerable.Range(0, 21).Select(day =>
            {
                var date = Start.AddDays(day);
                var craving = date.DayOfWeek == DayOfWeek.Friday ? 8 : ordinary[date.DayOfWeek];

                return Entry(day, craving: craving);
            }),
        ];
    }

    private static List<string> Kinds(IReadOnlyList<AnalyzeDiaryEntry> entries) =>
        [.. DiaryInsightsAnalyzer.Analyze(entries).Insights.Select(insight => insight.Kind)];

    private static AnalyzedInsight Only(IReadOnlyList<AnalyzeDiaryEntry> entries, string kind)
    {
        var found = DiaryInsightsAnalyzer.Analyze(entries).Insights.Where(insight => insight.Kind == kind).ToList();

        Assert.True(found.Count == 1, $"expected exactly one {kind}, got [{string.Join(", ", Kinds(entries))}]");

        return found[0];
    }

    private static void AssertSameAnalysis(DiaryAnalysis expected, DiaryAnalysis actual)
    {
        Assert.Equal(expected.Status, actual.Status);
        Assert.Equal(expected.EntryCount, actual.EntryCount);
        Assert.Equal(expected.MinimumEntries, actual.MinimumEntries);
        Assert.Equal(
            expected.Insights.Select(insight => (insight.Kind, insight.Statement, insight.Strategy, insight.Strength)),
            actual.Insights.Select(insight => (insight.Kind, insight.Statement, insight.Strategy, insight.Strength)));
    }

    [Fact]
    public void An_empty_diary_is_not_enough_data()
    {
        var analysis = DiaryInsightsAnalyzer.Analyze([]);

        Assert.Equal(DiaryInsightStatuses.NotEnoughData, analysis.Status);
        Assert.Equal(0, analysis.EntryCount);
        Assert.Empty(analysis.Insights);
    }

    [Fact]
    public void One_entry_short_of_the_minimum_is_not_enough_data()
    {
        var entries = Enumerable.Range(0, DiaryInsightsAnalyzer.MinimumEntries - 1).Select(day => Entry(day)).ToList();

        Assert.Equal(DiaryInsightStatuses.NotEnoughData, DiaryInsightsAnalyzer.Analyze(entries).Status);
    }

    [Fact]
    public void The_minimum_number_of_entries_is_enough_to_look()
    {
        var entries = Enumerable.Range(0, DiaryInsightsAnalyzer.MinimumEntries).Select(day => Entry(day)).ToList();

        Assert.Equal(DiaryInsightStatuses.Ok, DiaryInsightsAnalyzer.Analyze(entries).Status);
    }

    [Fact]
    public void A_short_diary_yields_no_insights_however_striking_it_looks()
    {
        List<AnalyzeDiaryEntry> entries =
        [
            Entry(0, craving: 10, triggers: ["стрес"], helped: ["разходка"]),
            Entry(4, craving: 10, triggers: ["стрес"], helped: ["разходка"]),
            Entry(11, craving: 10, triggers: ["стрес"], helped: ["разходка"]),
            Entry(18, craving: 10, triggers: ["стрес"], helped: ["разходка"]),
        ];

        var analysis = DiaryInsightsAnalyzer.Analyze(entries);

        Assert.Equal(DiaryInsightStatuses.NotEnoughData, analysis.Status);
        Assert.Empty(analysis.Insights);
    }

    [Fact]
    public void The_minimum_is_reported_whether_or_not_it_was_met()
    {
        Assert.Equal(DiaryInsightsAnalyzer.MinimumEntries, DiaryInsightsAnalyzer.Analyze([]).MinimumEntries);
        Assert.Equal(DiaryInsightsAnalyzer.MinimumEntries, DiaryInsightsAnalyzer.Analyze(ThreeWeeks()).MinimumEntries);
    }

    [Fact]
    public void An_elevated_friday_craving_is_detected()
    {
        var insight = Only(FridayHistory(), DiaryInsightsAnalyzer.KindCravingDay);

        Assert.Contains("петък", insight.Statement, StringComparison.Ordinal);

        Assert.Contains("8.0", insight.Statement, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(insight.Strategy));
    }

    [Fact]
    public void A_flat_week_names_no_day() =>
        Assert.DoesNotContain(DiaryInsightsAnalyzer.KindCravingDay, Kinds(ThreeWeeks(craving: 5)));

    [Fact]
    public void A_single_bad_day_does_not_become_a_weekday_pattern()
    {
        var entries = ThreeWeeks(craving: 2);
        entries[4] = Entry(4, craving: 10);

        Assert.DoesNotContain(DiaryInsightsAnalyzer.KindCravingDay, Kinds(entries));
    }

    [Fact]
    public void A_weekday_seen_twice_is_not_named()
    {
        var entries = Enumerable.Range(0, 14)
            .Select(day => Entry(day, craving: Start.AddDays(day).DayOfWeek == DayOfWeek.Friday ? 10 : 2))
            .ToList();

        Assert.DoesNotContain(DiaryInsightsAnalyzer.KindCravingDay, Kinds(entries));
    }

    [Fact]
    public void The_craving_spike_threshold_is_respected()
    {
        List<AnalyzeDiaryEntry> WithFridaysAt(int craving) =>
            [.. Enumerable.Range(0, 21).Select(day =>
                Entry(day, craving: Start.AddDays(day).DayOfWeek == DayOfWeek.Friday ? craving : 2))];

        var clears = (int)Math.Ceiling(2 + DiaryInsightsAnalyzer.CravingSpikeDelta);

        Assert.DoesNotContain(DiaryInsightsAnalyzer.KindCravingDay, Kinds(WithFridaysAt(clears - 1)));
        Assert.Contains(DiaryInsightsAnalyzer.KindCravingDay, Kinds(WithFridaysAt(clears)));
    }

    [Fact]
    public void A_recurring_trigger_is_named_with_a_strategy()
    {
        var entries = ThreeWeeks();

        foreach (var day in (int[])[0, 3, 7, 12, 18])
        {
            entries[day] = Entry(day, triggers: ["стрес"]);
        }

        var insight = Only(entries, DiaryInsightsAnalyzer.KindTrigger);

        Assert.Contains("стрес", insight.Statement, StringComparison.Ordinal);
        Assert.Contains("5", insight.Statement, StringComparison.Ordinal);
    }

    [Fact]
    public void A_users_own_trigger_word_gets_the_generic_strategy()
    {
        var entries = ThreeWeeks();

        foreach (var day in (int[])[0, 5, 9, 14, 20])
        {
            entries[day] = Entry(day, triggers: ["мачовете в събота"]);
        }

        var insight = Only(entries, DiaryInsightsAnalyzer.KindTrigger);

        Assert.Contains("мачовете в събота", insight.Statement, StringComparison.Ordinal);
        Assert.Contains("мачовете в събота", insight.Strategy, StringComparison.Ordinal);

        Assert.Contains("Забележи какво идва точно преди", insight.Strategy, StringComparison.Ordinal);
    }

    [Fact]
    public void A_trigger_seen_twice_is_not_a_pattern()
    {
        var entries = ThreeWeeks();
        entries[2] = Entry(2, triggers: ["скука"]);
        entries[9] = Entry(9, triggers: ["скука"]);

        Assert.DoesNotContain(DiaryInsightsAnalyzer.KindTrigger, Kinds(entries));
    }

    [Fact]
    public void A_rare_trigger_in_a_long_diary_is_not_a_pattern()
    {
        var entries = Enumerable.Range(0, 60).Select(day => Entry(day)).ToList();

        foreach (var day in (int[])[1, 20, 40])
        {
            entries[day] = Entry(day, triggers: ["пари"]);
        }

        Assert.DoesNotContain(DiaryInsightsAnalyzer.KindTrigger, Kinds(entries));
    }

    [Fact]
    public void Trigger_counting_ignores_case_and_keeps_the_common_spelling()
    {
        var entries = ThreeWeeks();

        (int Day, string Tag)[] tagged = [(0, "Стрес"), (4, "стрес"), (8, "стрес"), (13, "СТРЕС"), (17, "стрес")];

        foreach (var (day, tag) in tagged)
        {
            entries[day] = Entry(day, triggers: [tag]);
        }

        var insight = Only(entries, DiaryInsightsAnalyzer.KindTrigger);

        Assert.Contains("«стрес»", insight.Statement, StringComparison.Ordinal);
        Assert.Contains("5", insight.Statement, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rising_mood_is_reported_as_rising()
    {
        var entries = Enumerable.Range(0, 20).Select(day => Entry(day, mood: day < 10 ? 2 : 4)).ToList();

        var insight = Only(entries, DiaryInsightsAnalyzer.KindMoodTrend);

        Assert.Equal(
            "Настроението ти се подобрява — средно 4.0 от 5 през последните дни срещу 2.0 по-рано.",
            insight.Statement);
    }

    [Fact]
    public void A_falling_mood_is_reported_as_falling()
    {
        var entries = Enumerable.Range(0, 20).Select(day => Entry(day, mood: day < 10 ? 4 : 2)).ToList();

        var insight = Only(entries, DiaryInsightsAnalyzer.KindMoodTrend);

        Assert.Equal(
            "Настроението ти спада — средно 2.0 от 5 през последните дни срещу 4.0 по-рано.",
            insight.Statement);
    }

    [Fact]
    public void A_steady_mood_is_not_a_trend() =>
        Assert.DoesNotContain(DiaryInsightsAnalyzer.KindMoodTrend, Kinds(ThreeWeeks(mood: 3)));

    [Fact]
    public void A_small_mood_movement_is_not_a_trend()
    {
        var entries = Enumerable.Range(0, 20).Select(day => Entry(day, mood: day < 10 ? 3 : 4)).ToList();
        entries.AddRange(Enumerable.Range(0, 6).Select(day => Entry(20 + day, mood: 3)));

        Assert.DoesNotContain(DiaryInsightsAnalyzer.KindMoodTrend, Kinds(entries));
    }

    [Fact]
    public void Something_that_helped_more_than_once_is_named_back()
    {
        var entries = ThreeWeeks();
        entries[3] = Entry(3, helped: ["разходка"]);
        entries[10] = Entry(10, helped: ["разходка"]);

        var insight = Only(entries, DiaryInsightsAnalyzer.KindHelped);

        Assert.Contains("разходка", insight.Statement, StringComparison.Ordinal);
    }

    [Fact]
    public void Something_that_helped_once_is_not_yet_a_strategy()
    {
        var entries = ThreeWeeks();
        entries[3] = Entry(3, helped: ["музика"]);

        Assert.DoesNotContain(DiaryInsightsAnalyzer.KindHelped, Kinds(entries));
    }

    [Fact]
    public void At_most_three_insights_come_back()
    {
        var base_ = FridayHistory();

        var entries = base_
            .Select((row, index) => new AnalyzeDiaryEntry(
                row.EntryDate,
                index < 10 ? 2 : 5,
                row.Craving,
                false,
                index % 2 == 0 ? ["стрес"] : [],
                index % 3 == 0 ? ["разходка"] : []))
            .ToList();

        var analysis = DiaryInsightsAnalyzer.Analyze(entries);

        Assert.Equal(DiaryInsightsAnalyzer.MaximumInsights, analysis.Insights.Count);
        Assert.Equal(DiaryInsightStatuses.Ok, analysis.Status);
    }

    [Fact]
    public void A_problem_outranks_the_thing_that_is_working()
    {
        var entries = FridayHistory()
            .Select(row => new AnalyzeDiaryEntry(row.EntryDate, 3, row.Craving, false, [], ["разходка"]))
            .ToList();

        var ordered = Kinds(entries);

        Assert.True(
            ordered.IndexOf(DiaryInsightsAnalyzer.KindCravingDay) < ordered.IndexOf(DiaryInsightsAnalyzer.KindHelped));
    }

    [Fact]
    public void The_order_entries_arrive_in_does_not_change_the_answer()
    {
        var entries = FridayHistory();

        AssertSameAnalysis(
            DiaryInsightsAnalyzer.Analyze(entries),
            DiaryInsightsAnalyzer.Analyze([.. entries.AsEnumerable().Reverse()]));
    }

    [Fact]
    public void The_same_diary_analyses_the_same_way_twice()
    {
        var entries = FridayHistory();

        AssertSameAnalysis(DiaryInsightsAnalyzer.Analyze(entries), DiaryInsightsAnalyzer.Analyze(entries));
    }

    [Fact]
    public void Several_entries_on_one_day_are_handled()
    {
        var entries = ThreeWeeks();
        entries.Add(Entry(20, craving: 9));
        entries.Add(Entry(20, craving: 1));

        var analysis = DiaryInsightsAnalyzer.Analyze(entries);

        Assert.Equal(DiaryInsightStatuses.Ok, analysis.Status);
        Assert.Equal(23, analysis.EntryCount);
    }

    [Fact]
    public void A_very_long_history_is_trimmed_to_the_newest_entries()
    {
        var entries = Enumerable.Range(0, 400).Select(day => Entry(day, mood: 1)).ToList();

        Assert.Equal(DiaryInsightsAnalyzer.MaximumEntries, DiaryInsightsAnalyzer.Analyze(entries).EntryCount);
    }

    [Fact]
    public void Every_insight_carries_a_strategy()
    {
        foreach (var insight in DiaryInsightsAnalyzer.Analyze(FridayHistory()).Insights)
        {
            Assert.False(string.IsNullOrWhiteSpace(insight.Statement));
            Assert.False(string.IsNullOrWhiteSpace(insight.Strategy));
        }
    }
}
