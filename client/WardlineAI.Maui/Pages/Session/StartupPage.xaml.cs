
using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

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
        catch (Exception exception)
        {
            // Nothing here logs or displays the token.
            Spinner.IsRunning = false;
            StatusLabel.Text = "Could not reach the API.";
            UserIdLabel.Text = exception.Message;
        }
    }
}
