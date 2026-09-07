namespace WardlineAI.Maui.Tests;

// What the diary screen says about someone's own weeks, in every state it can
// be in.
//
// The distinction these tests exist to protect is between "there is not enough
// diary yet" and "we looked and found no pattern". They are opposite messages —
// one is an encouragement to keep writing, the other is a finding — and
// collapsing them would leave someone three days in believing the app had
// studied their life and found nothing in it.
//
// What a diary actually means is decided in the Python AI service and proved by
// its pytest suite. Nothing here re-tests that; what is tested here is what the
// screen does with each answer.
public class DiaryInsightsTests
{
    // ---- Not enough data ----------------------------------------------------

    [Fact]
    public void A_fresh_account_is_told_there_is_not_enough_diary_yet()
    {
        var panel = new DiaryInsightsPanel().Show(
            new DiaryInsights(DiaryInsightStatuses.NotEnoughData, [], 0, 0, null));

        Assert.Equal(DiaryInsightsPanel.PanelState.NotEnoughData, panel.State);
        Assert.Empty(panel.Insights);
        Assert.Equal(DiaryLabels.NotEnoughData, panel.Message);
    }

    // When the API has said how many more entries are needed, the screen says
    // it: "keep writing" is easier to act on with a number attached.
    [Fact]
    public void The_remaining_entries_are_named_when_the_api_has_said_how_many()
    {
        var panel = new DiaryInsightsPanel().Show(
            new DiaryInsights(DiaryInsightStatuses.NotEnoughData, [], 4, 7, DateTimeOffset.UtcNow));

        Assert.Equal(string.Format(DiaryLabels.NotEnoughDataWithCount, 3), panel.Message);
    }

    // And when it has not, no number is invented. A threshold this app does not
    // own is not one it may promise anything about.
    [Fact]
    public void No_count_is_invented_when_nobody_has_been_asked_yet()
    {
        var panel = new DiaryInsightsPanel().Show(
            new DiaryInsights(DiaryInsightStatuses.NotEnoughData, [], 4, 0, null));

        Assert.Equal(DiaryLabels.NotEnoughData, panel.Message);
    }

    // ---- Nothing found ------------------------------------------------------

    // The distinction this whole feature rests on. Enough diary was read, and
    // nothing stood out — a finding, said as one, and never the same sentence as
    // "keep writing".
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

    // ---- Showing insights ---------------------------------------------------

    [Fact]
    public void Insights_are_shown_with_the_wording_the_api_sent()
    {
        var panel = new DiaryInsightsPanel().Show(Reading(
            new DiaryInsight("craving_day_spike", "В петък желанието е по-силно.", "Планирай петъка.")));

        Assert.Equal(DiaryInsightsPanel.PanelState.Loaded, panel.State);
        Assert.Null(panel.Message);

        var insight = Assert.Single(panel.Insights);

        // Rendered verbatim. The sentences are the AI service's, in Bulgarian,
        // and this app neither writes nor edits one.
        Assert.Equal("В петък желанието е по-силно.", insight.Statement);
        Assert.Equal("Планирай петъка.", insight.Strategy);
    }

    // The spec asks for one to three. More than three sentences about oneself,
    // read on a bad evening, is a report nobody finishes.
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

    // An observation about someone's own worst days, handed over with nothing to
    // do about it, is a burden rather than an insight — so one without a
    // strategy is dropped rather than shown half-finished.
    [Fact]
    public void An_insight_with_no_strategy_is_not_shown()
    {
        var panel = new DiaryInsightsPanel().Show(Reading(
            new DiaryInsight("trigger_frequency", "«стрес» се повтаря.", "   "),
            new DiaryInsight("mood_trend", "Настроението се подобрява.", "Продължавай.")));

        Assert.Equal("mood_trend", Assert.Single(panel.Insights).Kind);
    }

    // Dropping every statement leaves the screen where it would have been with
    // none: a finding of nothing, not a blank space.
    [Fact]
    public void Dropping_every_insight_falls_back_to_no_pattern()
    {
        var panel = new DiaryInsightsPanel().Show(Reading(
            new DiaryInsight("trigger_frequency", "   ", "   ")));

        Assert.Equal(DiaryInsightsPanel.PanelState.NoPattern, panel.State);
        Assert.Equal(DiaryLabels.NoPatternYet, panel.Message);
    }

    // ---- Loading and failure ------------------------------------------------

    // No statements while a request is in flight — least of all the previous
    // reading's, which would read as current.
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

    // A failure must never be mistaken for a finding. "We could not load this"
    // and "there is no pattern" are different things to be told about oneself.
    [Fact]
    public void A_failure_is_not_reported_as_a_finding()
    {
        var failed = new DiaryInsightsPanel().Failed();

        var nothingFound = new DiaryInsightsPanel().Show(
            new DiaryInsights(DiaryInsightStatuses.Ok, [], 21, 7, DateTimeOffset.UtcNow));

        Assert.NotEqual(nothingFound.Message, failed.Message);
        Assert.False(nothingFound.CanRetry);
    }

    // Only the error state offers a retry: the others are answers, not failures.
    [Theory]
    [InlineData(DiaryInsightStatuses.Ok)]
    [InlineData(DiaryInsightStatuses.NotEnoughData)]
    public void An_answer_is_not_something_to_retry(string status)
    {
        var panel = new DiaryInsightsPanel().Show(
            new DiaryInsights(status, [], 21, 7, DateTimeOffset.UtcNow));

        Assert.False(panel.CanRetry);
    }

    // ---- Through the service ------------------------------------------------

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

        // Authenticated like every other call — the handler attaches the token,
        // and nothing in the insights service touches it.
        Assert.All(harness.Api.ObservedAuthorizationHeaders.TakeLast(1), Assert.NotNull);
    }

    // Someone whose insights will not load can still write today's entry. That
    // is the whole point of the panel owning its own error state.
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
