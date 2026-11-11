using WardlineAI.Maui.Services.Account;

namespace WardlineAI.Maui.Pages.Account;

public partial class SaveAccountPage : ContentPage, IQueryAttributable
{
    private readonly AccountService _accounts;
    private readonly StartupRouter _router;

    // Opened from the first screen rather than later from Settings.
    private bool _onTheWayIn;

    public SaveAccountPage(AccountService accounts, StartupRouter router)
    {
        InitializeComponent();

        _accounts = accounts;
        _router = router;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) =>
        _onTheWayIn = query.ContainsKey(AppRoutes.OnTheWayIn);

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // A user who already has credentials cannot change them, so the form is
        // replaced by what their username is rather than left there to fail.
        if (await _accounts.GetAsync() is { Username: { } username })
        {
            ShowAlreadyClaimed(username);
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        SetBusy(true);

        try
        {
            var result = await _accounts.ClaimAsync(
                UsernameEntry.Text, PasswordEntry.Text, PasswordAgainEntry.Text);

            if (result.Succeeded)
            {
                // The password fields are cleared the moment they are no longer
                // needed, so the saved password is not left sitting on screen.
                PasswordEntry.Text = string.Empty;
                PasswordAgainEntry.Text = string.Empty;

                ShowStatus(AccountLabels.Saved);
                SaveButton.IsVisible = false;
                UsernameEntry.IsEnabled = false;

                OfferTheWayOn();

                return;
            }

            ShowStatus(result.Error!);
        }
        finally
        {
            SetBusy(false);
        }
    }

    // Carries on into the app, which is what this screen is a step of when it
    // was opened from the first screen. A deliberate tap rather than an
    // automatic jump: with no password reset, "запиши си паролата" is the one
    // message that must not flash past.
    private async void OnContinueClicked(object? sender, EventArgs e)
    {
        ContinueButton.IsEnabled = false;

        try
        {
            if (!await AppNavigator.GoAsync(await _router.ResolveAfterWelcomeAsync()))
            {
                ShowStatus(AccountLabels.ConnectionFailed);
            }
        }
        catch (Exception)
        {
            ShowStatus(AccountLabels.ConnectionFailed);
        }
        finally
        {
            ContinueButton.IsEnabled = true;
        }
    }

    private void ShowAlreadyClaimed(string username)
    {
        UsernameEntry.Text = username;
        UsernameEntry.IsEnabled = false;
        PasswordEntry.IsVisible = false;
        PasswordAgainEntry.IsVisible = false;
        SaveButton.IsVisible = false;

        ShowStatus(AccountLabels.SettingsEntryClaimed + username);

        // Somebody who saved an account and closed the app before choosing a
        // mode comes back here: the way on has to be offered, not only the name
        // they already have.
        OfferTheWayOn();
    }

    private void OfferTheWayOn() => ContinueButton.IsVisible = _onTheWayIn;

    private void SetBusy(bool busy)
    {
        Spinner.IsRunning = busy;
        Spinner.IsVisible = busy;
        SaveButton.IsEnabled = !busy;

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
