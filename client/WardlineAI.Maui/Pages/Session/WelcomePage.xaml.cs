
namespace WardlineAI.Maui.Pages.Session;

public partial class WelcomePage : ContentPage
{
    private readonly WelcomeFlow _flow;

    public WelcomePage(WelcomeFlow flow)
    {
        InitializeComponent();

        _flow = flow;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        // Coming back from a claim or a login that was abandoned leaves the
        // three choices exactly as they were, with nothing still disabled.
        SetBusy(false);
        ErrorLabel.IsVisible = false;
    }

    private async void OnCreateAccountClicked(object? sender, EventArgs e) =>
        await Open(_flow.CreateAccountRoute);

    private async void OnLoginClicked(object? sender, EventArgs e) => await Open(_flow.LoginRoute);

    private async void OnContinueClicked(object? sender, EventArgs e)
    {
        SetBusy(true);

        try
        {
            if (!await AppNavigator.GoAsync(await _flow.ContinueAnonymouslyAsync()))
            {
                ShowError(WelcomeLabels.FirstScreenNotOpened);
            }
        }
        catch (Exception)
        {
            ShowError(WelcomeLabels.ConnectionFailed);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task Open(string route)
    {
        if (!await AppNavigator.GoAsync(route))
        {
            ShowError(WelcomeLabels.FirstScreenNotOpened);
        }
    }

    private void SetBusy(bool busy)
    {
        Spinner.IsRunning = busy;
        Spinner.IsVisible = busy;

        CreateAccountButton.IsEnabled = !busy;
        LoginButton.IsEnabled = !busy;
        ContinueButton.IsEnabled = !busy;

        if (busy)
        {
            ErrorLabel.IsVisible = false;
        }
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }
}
