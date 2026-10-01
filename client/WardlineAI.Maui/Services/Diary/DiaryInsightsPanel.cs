namespace WardlineAI.Maui.Services.Diary;

public sealed class DiaryInsightsPanel
{
    public const int MaxShown = 3;

    public enum PanelState
    {
        Loading,

        Loaded,

        NoPattern,

        NotEnoughData,

        Error,
    }

    public PanelState State { get; private set; } = PanelState.Loading;

    public IReadOnlyList<DiaryInsight> Insights { get; private set; } = [];

    public string? Message { get; private set; } = null;

    public bool CanRetry => State is PanelState.Error;

    public DiaryInsightsPanel Loading()
    {
        State = PanelState.Loading;
        Insights = [];
        Message = null;

        return this;
    }

    public DiaryInsightsPanel Show(DiaryInsights insights)
    {
        if (insights.Status != DiaryInsightStatuses.Ok)
        {
            State = PanelState.NotEnoughData;
            Insights = [];
            Message = NotEnoughDataMessage(insights);

            return this;
        }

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

    private static string NotEnoughDataMessage(DiaryInsights insights)
    {
        var remaining = insights.MinimumEntries - insights.EntryCount;

        return insights.MinimumEntries > 0 && remaining > 0
            ? string.Format(DiaryLabels.NotEnoughDataWithCount, remaining)
            : DiaryLabels.NotEnoughData;
    }
}
