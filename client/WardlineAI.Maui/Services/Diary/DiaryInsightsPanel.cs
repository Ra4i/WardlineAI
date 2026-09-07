namespace WardlineAI.Maui.Services.Diary;

// What the insights section of the diary screen says, in every state it can be
// in.
//
// Free of Microsoft.Maui types so the test project links it in and asserts the
// wording without a device — the same arrangement DashboardCard uses, and for
// the same reason: which sentence a person is shown about their own diary is
// logic, not layout.
//
// Four states, and the difference between the middle two is the point of the
// whole feature. "There is not enough diary yet" is an encouragement to keep
// writing; "we looked and found no pattern" is a finding. Collapsing them would
// leave someone three days in believing the app had studied their life and found
// nothing in it.
public sealed class DiaryInsightsPanel
{
    // At most this many statements on screen at once.
    //
    // The API already returns no more than three. This is here anyway, because
    // the number of sentences a person is asked to take in about themselves is
    // the screen's business and should not silently follow a change made in
    // another service.
    public const int MaxShown = 3;

    public enum PanelState
    {
        // Waiting on the API.
        Loading,

        // Statements to show.
        Loaded,

        // Enough diary was read, and nothing stood out. A real finding, said as
        // one.
        NoPattern,

        // Too little diary to say anything yet.
        NotEnoughData,

        // The call failed. Carries a retry, like the dashboard's cards.
        Error,
    }

    public PanelState State { get; private set; } = PanelState.Loading;

    // The statements, at most MaxShown, or empty in every other state.
    public IReadOnlyList<DiaryInsight> Insights { get; private set; } = [];

    // The line shown instead of statements, or null when there are statements.
    public string? Message { get; private set; } = null;

    public bool CanRetry => State is PanelState.Error;

    public DiaryInsightsPanel Loading()
    {
        State = PanelState.Loading;
        Insights = [];
        Message = null;

        return this;
    }

    // Takes what the API returned and decides which of the three loaded states
    // this is.
    public DiaryInsightsPanel Show(DiaryInsights insights)
    {
        if (insights.Status != DiaryInsightStatuses.Ok)
        {
            State = PanelState.NotEnoughData;
            Insights = [];
            Message = NotEnoughDataMessage(insights);

            return this;
        }

        // An "ok" status with nothing in it is a finding, not a gap. Anything
        // missing its words is dropped rather than rendered as a blank line.
        var usable = insights.Insights
            .Where(insight =>
                !string.IsNullOrWhiteSpace(insight.Statement)
                && !string.IsNullOrWhiteSpace(insight.Strategy))
            .Take(MaxShown)
            .ToList();

        if (usable.Count == 0)
        {
            State = PanelState.NoPattern;
            Insights = [];
            Message = DiaryLabels.NoPatternYet;

            return this;
        }

        State = PanelState.Loaded;
        Insights = usable;
        Message = null;

        return this;
    }

    public DiaryInsightsPanel Failed()
    {
        State = PanelState.Error;
        Insights = [];
        Message = DiaryLabels.InsightsFailed;

        return this;
    }

    // How much more diary is needed, when the API has said.
    //
    // Only when it has. MinimumEntries is zero until an analysis has actually
    // run, and naming a number the AI service has not given would be this app
    // promising something about a threshold it does not own — a small lie, and
    // exactly the kind this feature exists not to tell.
    private static string NotEnoughDataMessage(DiaryInsights insights)
    {
        var remaining = insights.MinimumEntries - insights.EntryCount;

        return insights.MinimumEntries > 0 && remaining > 0
            ? string.Format(DiaryLabels.NotEnoughDataWithCount, remaining)
            : DiaryLabels.NotEnoughData;
    }
}
