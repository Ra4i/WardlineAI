namespace WardlineAI.Maui.Services;

public enum CardState
{
    // Waiting on the backend. Shows a spinner, never a value — least of all a
    // zero, which reads as real data.
    Loading,

    // Real data, from a real endpoint.
    Loaded,

    // The feature behind this card does not exist yet. Says so, in words, and
    // names the task that will fill it in.
    Placeholder,

    // The call failed. Carries a retry, because a dashboard that goes blank on
    // a dropped connection is worse than one that admits it.
    Error,
}

// One dashboard card: a title, a value, and an action. All three dashboards are
// built out of these and nothing else, so a later task swapping a stub for real
// data is a one-line change to the state, not a change to any layout.
//
// The state lives here rather than in the view because "loading, loaded,
// placeholder, error" is logic, and this file is free of Microsoft.Maui types
// so the test project can link it in and assert every transition on plain
// net10.0. DashboardCardView draws whatever this says.
public sealed class DashboardCard
{
    // The one thing a placeholder card is allowed to show. Deliberately not a
    // number and not an empty string: a card reading "0" or "—" is indistinguishable
    // from a real measurement of nothing.
    public const string NotYetAvailable = "Още не е налично";

    public const string Unreachable = "Няма връзка със сървъра.";

    public const string RetryLabel = "Опитай отново";

    public DashboardCard(string title, string actionLabel, string actionRoute)
    {
        Title = title;
        ActionLabel = actionLabel;
        ActionRoute = actionRoute;
    }

    public string Title { get; }

    public string ActionLabel { get; }

    public string ActionRoute { get; }

    public CardState State { get; private set; } = CardState.Loading;

    // The line under the title. Null while loading, and null on a card that is
    // nothing but a way to another screen.
    public string? Value { get; private set; }

    // A card whose whole purpose is navigation — a quick link. It has nothing to
    // fetch, so it is usable from the moment it is built and stays usable when
    // the backend is down. On the problem dashboard one of these is SOS, which
    // is reason enough not to let a failed profile call disable them.
    public static DashboardCard Link(string title, string actionLabel, string actionRoute) =>
        new(title, actionLabel, actionRoute) { State = CardState.Loaded };

    // In an error state the action is the retry, not the navigation.
    public bool CanRetry => State is CardState.Error;

    public DashboardCard Loading()
    {
        State = CardState.Loading;
        Value = null;

        return this;
    }

    public DashboardCard Show(string value)
    {
        State = CardState.Loaded;
        Value = value;

        return this;
    }

    // Names the task rather than saying only "coming soon": on a build where
    // half the dashboard is stubbed, which half matters to whoever is looking.
    public DashboardCard Awaiting(string task)
    {
        State = CardState.Placeholder;
        Value = $"{NotYetAvailable} · {task}";

        return this;
    }

    public DashboardCard Failed()
    {
        State = CardState.Error;
        Value = Unreachable;

        return this;
    }
}
