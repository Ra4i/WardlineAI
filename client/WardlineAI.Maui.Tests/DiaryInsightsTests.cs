namespace WardlineAI.Maui.Tests;

public class DiaryInsightsTests
{
    [Fact]
    public void A_fresh_account_is_told_there_is_not_enough_diary_yet()
    {
        var panel = new DiaryInsightsPanel().Show(
            new DiaryInsights(DiaryInsightStatuses.NotEnoughData, [], 0, 0, null));

        Assert.Equal(DiaryInsightsPanel.PanelState.NotEnoughData, panel.State);
        Assert.Empty(panel.Insights);
        Assert.Equal(DiaryLabels.NotEnoughData, panel.Message);
    }

    [Fact]
    public void The_remaining_entries_are_named_when_the_api_has_said_how_many()
    {
        var panel = new DiaryInsightsPanel().Show(
            new DiaryInsights(DiaryInsightStatuses.NotEnoughData, [], 4, 7, DateTimeOffset.UtcNow));

        Assert.Equal(string.Format(DiaryLabels.NotEnoughDataWithCount, 3), panel.Message);
    }

    [Fact]
    public void No_count_is_invented_when_nobody_has_been_asked_yet()
    {
        var panel = new DiaryInsightsPanel().Show(
            new DiaryInsights(DiaryInsightStatuses.NotEnoughData, [], 4, 0, null));

        Assert.Equal(DiaryLabels.NotEnoughData, panel.Message);
    }

    [Fact]
    public void Finding_nothing_is_said_differently_from_having_too_little()
    {
        var nothingFound = new DiaryInsightsPanel().Show(
            new DiaryInsights(DiaryInsightStatuses.Ok, [], 21, 7, DateTimeOffset.UtcNow));

        var tooLittle = new DiaryInsightsPanel().Show(
            new DiaryInsights(DiaryInsightStatuses.NotEnoughData, [], 3, 7, DateTimeOffset.UtcNow));

        Assert.Equal(DiaryInsightsPanel.PanelState.NoPattern, nothingFound.State);
        Assert.Equal(DiaryLabels.NoPatternYet, nothingFound.Message);

        Assert.Equal(DiaryInsightsPanel.PanelState.NotEnoughData, tooLittle.State);
        Assert.NotEqual(nothingFound.Message, tooLittle.Message);
    }

    [Fact]
    public void Insights_are_shown_with_the_wording_the_api_sent()
    {
        var panel = new DiaryInsightsPanel().Show(Reading(
            new DiaryInsight("craving_day_spike", "В петък желанието е по-силно.", "Планирай петъка.")));

        Assert.Equal(DiaryInsightsPanel.PanelState.Loaded, panel.State);
        Assert.Null(panel.Message);

        var insight = Assert.Single(panel.Insights);

        Assert.Equal("В петък желанието е по-силно.", insight.Statement);
        Assert.Equal("Планирай петъка.", insight.Strategy);
    }

    [Fact]
    public void At_most_three_insights_are_shown()
    {
        var panel = new DiaryInsightsPanel().Show(Reading(
            new DiaryInsight("craving_day_spike", "Едно.", "А."),
            new DiaryInsight("trigger_frequency", "Две.", "Б."),
            new DiaryInsight("mood_trend", "Три.", "В."),
            new DiaryInsight("helped_repeat", "Четири.", "Г.")));

        Assert.Equal(DiaryInsightsPanel.MaxShown, panel.Insights.Count);
        Assert.Equal("Едно.", panel.Insights[0].Statement);
    }

    [Fact]
    public void An_insight_with_no_strategy_is_not_shown()
    {
        var panel = new DiaryInsightsPanel().Show(Reading(
            new DiaryInsight("trigger_frequency", "«стрес» се повтаря.", "   "),
            new DiaryInsight("mood_trend", "Настроението се подобрява.", "Продължавай.")));

        Assert.Equal("mood_trend", Assert.Single(panel.Insights).Kind);
    }

    [Fact]
    public void Dropping_every_insight_falls_back_to_no_pattern()
    {
        var panel = new DiaryInsightsPanel().Show(Reading(
            new DiaryInsight("trigger_frequency", "   ", "   ")));

        Assert.Equal(DiaryInsightsPanel.PanelState.NoPattern, panel.State);
        Assert.Equal(DiaryLabels.NoPatternYet, panel.Message);
    }

    [Fact]
    public void Nothing_is_claimed_while_the_reading_is_loading()
    {
        var panel = new DiaryInsightsPanel().Show(Reading(
            new DiaryInsight("mood_trend", "Настроението спада.", "Кажи на един човек.")));

        panel.Loading();

        Assert.Equal(DiaryInsightsPanel.PanelState.Loading, panel.State);
        Assert.Empty(panel.Insights);
        Assert.Null(panel.Message);
    }

    [Fact]
    public void A_failed_call_says_so_and_offers_a_retry()
    {
        var panel = new DiaryInsightsPanel().Failed();

        Assert.Equal(DiaryInsightsPanel.PanelState.Error, panel.State);
        Assert.Equal(DiaryLabels.InsightsFailed, panel.Message);
        Assert.True(panel.CanRetry);
        Assert.Empty(panel.Insights);
    }

    [Fact]
    public void A_failure_is_not_reported_as_a_finding()
    {
        var failed = new DiaryInsightsPanel().Failed();

        var nothingFound = new DiaryInsightsPanel().Show(
            new DiaryInsights(DiaryInsightStatuses.Ok, [], 21, 7, DateTimeOffset.UtcNow));

        Assert.NotEqual(nothingFound.Message, failed.Message);
        Assert.False(nothingFound.CanRetry);
    }

    [Theory]
    [InlineData(DiaryInsightStatuses.Ok)]
    [InlineData(DiaryInsightStatuses.NotEnoughData)]
    public void An_answer_is_not_something_to_retry(string status)
    {
        var panel = new DiaryInsightsPanel().Show(
            new DiaryInsights(status, [], 21, 7, DateTimeOffset.UtcNow));

        Assert.False(panel.CanRetry);
    }

    [Fact]
    public async Task Insights_are_fetched_over_the_authenticated_client()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.Insights = new DiaryInsights(
            DiaryInsightStatuses.Ok,
            [new DiaryInsight("helped_repeat", "«разходка» помага.", "Включвай я и в добрите дни.")],
            21,
            7,
            DateTimeOffset.UtcNow);

        var insights = await services.Insights.GetAsync();

        Assert.Equal(DiaryInsightStatuses.Ok, insights.Status);
        Assert.Equal("«разходка» помага.", Assert.Single(insights.Insights).Statement);
        Assert.Equal(1, harness.Api.InsightsRequests);

        Assert.All(harness.Api.ObservedAuthorizationHeaders.TakeLast(1), Assert.NotNull);
    }

    [Fact]
    public async Task A_failed_insights_call_does_not_stop_the_diary_working()
    {
        var harness = ClientHarness.Create();
        var services = harness.Launch();

        await services.Session.InitializeAsync();

        harness.Api.FailNextInsights = true;

        await Assert.ThrowsAnyAsync<Exception>(() => services.Insights.GetAsync());

        var saved = await services.Diary.CreateAsync(new CreateDiaryEntry(
            3, 4, false, [], [], null, Guid.NewGuid().ToString()));

        Assert.NotEmpty(saved.EntryId);
    }

    private static DiaryInsights Reading(params DiaryInsight[] insights) =>
        new(DiaryInsightStatuses.Ok, insights, 21, 7, DateTimeOffset.UtcNow);
}
