namespace WardlineAI.Maui.Services.Dashboard;

public enum CardState
{
    Loading,

    Loaded,

    Empty,

    Error,
}

public sealed class DashboardCard
{
    public const string NoDataYet = "Още няма данни";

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

    // False for a card that only displays a value, e.g. one whose target screen is hidden.
    public bool HasAction { get; init; } = true;

    // Shown instead of ActionLabel while the card has no data to act on.
    public string? EmptyActionLabel { get; init; }

    public string CurrentActionLabel =>
        State is CardState.Empty && EmptyActionLabel is not null ? EmptyActionLabel : ActionLabel;

    public CardState State { get; private set; } = CardState.Loading;

    public string? Value { get; private set; }

    public static DashboardCard Link(string title, string actionLabel, string actionRoute) =>
        new(title, actionLabel, actionRoute) { State = CardState.Loaded };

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

    public DashboardCard Empty()
    {
        State = CardState.Empty;
        Value = NoDataYet;

        return this;
    }

    public DashboardCard Failed()
    {
        State = CardState.Error;
        Value = Unreachable;

        return this;
    }
}
