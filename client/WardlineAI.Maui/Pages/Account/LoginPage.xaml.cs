using WardlineAI.Maui.Services.Account;

namespace WardlineAI.Maui.Pages.Account;

public partial class LoginPage : ContentPage
{
    private readonly LoginFlow _login;

    public LoginPage(LoginFlow login)
    {
        InitializeComponent();

        _login = login;
    }

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        SetBusy(true);

        try
        {
            var outcome = await _login.SubmitAsync(UsernameEntry.Text, PasswordEntry.Text);

            if (outcome.Route is not { } route)
            {
                // The generic message, whatever actually went wrong, and the
                // screen stays where it is with the session it arrived with.
                ShowStatus(outcome.Error!);

                return;
            }

            // The token has been replaced, so the field is cleared before
            // anything else happens on this screen.
            PasswordEntry.Text = string.Empty;

            if (!await AppNavigator.GoAsync(route))
            {
                ShowStatus(AccountLabels.ConnectionFailed);
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    // Goes back to where the user came from with the anonymous session they
    // arrived with: nothing on this screen has touched it unless a login
    // succeeded.
    private async void OnContinueClicked(object? sender, EventArgs e)
    {
        if (!await AppNavigator.GoBackAsync())
        {
            await AppNavigator.GoAsync(await _login.ContinueAnonymouslyAsync());
        }
    }

    private void SetBusy(bool busy)
    {
        Spinner.IsRunning = busy;
        Spinner.IsVisible = busy;
        LoginButton.IsEnabled = !busy;
        ContinueButton.IsEnabled = !busy;

        if (busy)
        {
            StatusLabel.IsVisible = false;
        }
    }

    private void ShowStatus(string message)
    {
        StatusLabel.Text = message;
        StatusLabel.IsVisible = true;
    }
}
