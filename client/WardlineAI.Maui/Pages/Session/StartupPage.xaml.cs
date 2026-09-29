

namespace WardlineAI.Maui.Pages.Session;

// The launch screen. Establishes the anonymous session, then hands off to mode
// selection or straight to the chosen mode's dashboard.
public partial class StartupPage : ContentPage
{
    private readonly StartupRouter _router;
    private readonly SessionService _session;

    public StartupPage(StartupRouter router, SessionService session)
    {
        InitializeComponent();

        _router = router;
        _session = session;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await StartAsync();
    }

    private async void OnRetryClicked(object? sender, EventArgs e) => await StartAsync();

    private async Task StartAsync()
    {
        Spinner.IsRunning = true;
        StatusLabel.Text = "Starting an anonymous session…";
        UserIdLabel.Text = null;
        RetryButton.IsVisible = false;

        try
        {
            var route = await _router.ResolveStartRouteAsync();

            UserIdLabel.Text = _session.UserId;

            if (!await AppNavigator.GoAsync(route))
            {
                Spinner.IsRunning = false;
                StatusLabel.Text = "Could not open the app's first screen.";
            }
        }
        catch (Exception)
        {
            // The raw exception (offline, DNS failure, timeout — all look the
            // same from here) never reaches the screen: a calm, translated
            // message plus a retry is what TASK-018's "no raw errors" rule
            // asks for everywhere else, and this launch screen is not an
            // exception to it. The SOS overlay above (see App.xaml) means
            // help is reachable even from this failed state.
            Spinner.IsRunning = false;
            StatusLabel.Text = "Не успяхме да се свържем. Провери връзката си и опитай пак.";
            RetryButton.IsVisible = true;
        }
    }
}
