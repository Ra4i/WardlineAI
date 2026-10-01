namespace WardlineAI.Maui.Services.Progress;

public sealed class ProgressPanel
{
    public enum PanelState
    {
        Loading,

        Loaded,

        Empty,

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
