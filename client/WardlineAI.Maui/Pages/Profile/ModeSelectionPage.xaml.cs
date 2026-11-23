
namespace WardlineAI.Maui.Pages.Profile;

public partial class ModeSelectionPage : ContentPage
{
    private readonly ProfileService _profile;

    public ModeSelectionPage(ProfileService profile)
    {
        InitializeComponent();

        _profile = profile;

        FriendButton.IsVisible = AppModes.IsSelectable(AppMode.Friend);
    }

    private void OnProblemSelected(object? sender, EventArgs e) => _ = SelectAsync(AppMode.Problem);

    private void OnParentSelected(object? sender, EventArgs e) => _ = SelectAsync(AppMode.Parent);

    private void OnFriendSelected(object? sender, EventArgs e) => _ = SelectAsync(AppMode.Friend);

    private async void OnLoginClicked(object? sender, EventArgs e) =>
        await AppNavigator.GoAsync(AppRoutes.Login);

    private async Task SelectAsync(AppMode mode)
    {
        SetBusy(true);

        try
        {
            var route = await _profile.SetModeAsync(mode);

            if (!await AppNavigator.GoAsync(route))
            {
                ShowError(WelcomeLabels.ChoiceSavedButNotOpened);
            }
        }
        catch (Exception)
        {
            ShowError(WelcomeLabels.ChoiceNotSaved);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        ProblemButton.IsEnabled = !busy;
        ParentButton.IsEnabled = !busy;
        FriendButton.IsEnabled = !busy;
        LoginButton.IsEnabled = !busy;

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
