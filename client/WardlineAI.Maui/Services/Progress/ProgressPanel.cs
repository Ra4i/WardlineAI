namespace WardlineAI.Maui.Services.Progress;

// What the Progress screen says, in every state it can be in — the same
// arrangement as DiaryInsightsPanel, and for the same reason: which sentence
// someone sees about their own history is logic, not layout, and belongs
// somewhere a test can reach without a device.
public sealed class ProgressPanel
{
    public enum PanelState
    {
        Loading,

        // At least one snapshot came back. Individual charts still decide for
        // themselves whether they have enough to draw — see
        // ProgressCalculations — since "some history" and "enough for a mood
        // trend" are different thresholds.
        Loaded,

        // The range came back with nothing in it at all — an honest state for
        // a new account, never rendered as a broken or empty chart.
        Empty,

        // The call failed. Carries a retry, like every other panel in this
        // app.
        Error,
    }

    public PanelState State { get; private set; } = PanelState.Loading;

    public string Range { get; private set; } = ProgressRanges.Default;

    public IReadOnlyList<ProgressSnapshot> Snapshots { get; private set; } = [];

    public bool CanRetry => State is PanelState.Error;

    public ProgressPanel Loading(string range)
    {
        State = PanelState.Loading;
        Range = range;
        Snapshots = [];

        return this;
    }

    public ProgressPanel Show(ProgressResponse response)
    {
        Range = response.Range;
        Snapshots = response.Snapshots;
        State = Snapshots.Count == 0 ? PanelState.Empty : PanelState.Loaded;

        return this;
    }

    public ProgressPanel Failed()
    {
        State = PanelState.Error;
        Snapshots = [];

        return this;
    }
}
