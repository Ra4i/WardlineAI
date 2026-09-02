using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

// Shown once, on the first launch where the account has no mode yet. Choosing
// one is a PATCH to the API, so the choice survives a reinstall and not merely
// a restart.
public partial class ModeSelectionPage : ContentPage
{
    private readonly ProfileService _profile;

    public ModeSelectionPage(ProfileService profile)
    {
        InitializeComponent();

        _profile = profile;
    }

    private void OnProblemSelected(object? sender, EventArgs e) => _ = SelectAsync(AppMode.Problem);

    private void OnParentSelected(object? sender, EventArgs e) => _ = SelectAsync(AppMode.Parent);

    private void OnFriendSelected(object? sender, EventArgs e) => _ = SelectAsync(AppMode.Friend);

    private async Task SelectAsync(AppMode mode)
    {
        SetBusy(true);

        try
        {
            // ProfileService returns the route, so this page never decides
            // where a mode leads — Settings reuses the same call later.
            await Shell.Current.GoToAsync(await _profile.SetModeAsync(mode));
        }
        catch (Exception)
        {
            // Leaves the user on this screen with all three options still live:
            // a failed PATCH means no mode was stored, so there is nowhere to go.
            ErrorLabel.Text = "Could not save your choice. Please try again.";
            ErrorLabel.IsVisible = true;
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

        if (busy)
        {
            ErrorLabel.IsVisible = false;
        }
    }
}
