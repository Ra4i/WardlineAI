
namespace WardlineAI.Maui.Pages.Session;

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
        StatusLabel.Text = WelcomeLabels.StartingSession;
        UserIdLabel.Text = null;
        RetryButton.IsVisible = false;

        try
        {
            var route = await _router.ResolveStartRouteAsync();

            UserIdLabel.Text = _session.UserId;

            if (!await AppNavigator.GoAsync(route))
            {
                Spinner.IsRunning = false;
                StatusLabel.Text = WelcomeLabels.FirstScreenNotOpened;
            }
        }
        catch (Exception)
        {
            Spinner.IsRunning = false;
            StatusLabel.Text = WelcomeLabels.ConnectionFailed;
            RetryButton.IsVisible = true;
        }
    }
}
