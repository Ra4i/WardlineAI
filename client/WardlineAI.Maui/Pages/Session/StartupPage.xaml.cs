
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
            Spinner.IsRunning = false;
            StatusLabel.Text = "Не успяхме да се свържем. Провери връзката си и опитай пак.";
            RetryButton.IsVisible = true;
        }
    }
}
