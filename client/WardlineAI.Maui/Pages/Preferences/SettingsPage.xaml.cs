
namespace WardlineAI.Maui.Pages.Preferences;

// Reads preferences on load and writes each change straight back, so a value is
// never held only in the UI: relaunching shows what the server stored.
//
// Nothing here acts on a preference. Sending a notification, defaulting to safe
// mode and enforcing the app lock belong to the features that own them; this
// screen only persists the values.
public partial class SettingsPage : ContentPage
{
    private readonly PreferencesService _preferences;
    private readonly ProfileService _profile;

    // Assigning a Switch's IsToggled or a Picker's SelectedIndex raises the same
    // event a tap does. Without this guard, binding the loaded values would PATCH
    // every one of them straight back.
    //
    // Two flags rather than one: the preferences and the mode are separate
    // endpoints loaded by separate requests, and a shared flag would let a slow
    // /preferences response fall outside the window that protects the mode
    // picker — or, worse, open that window while the user is genuinely tapping.
    private bool _bindingPreferences;
    private bool _bindingMode;

    // What the server last told us it holds. The event guards above are the
    // first line; comparing against these is the second, and it is the one that
    // survives a re-entrant or out-of-order bind. A picker that comes back
    // holding the value it already had is not a change and must not PATCH.
    //
    // Null mode means the account has never chosen one, which is a real state
    // rather than a missing value — see BindMode.
    private AppMode? _storedMode;
    private string? _storedLanguage;

    // Set once a mode change has navigated away from this page.
    //
    // A mode change replaces the whole navigation stack, so this page is on its
    // way out while its own async continuations are still running. Everything
    // that touches a control checks this first: a page the shell has already
    // replaced must not be writing to pickers, because on Android that is how a
    // dialog ends up on top of whatever screen replaced it.
    private bool _navigated;

    // What the retry button does, or null when there is nothing to retry.
    // Holding the failed action itself is what makes the error retryable
    // without the user having to leave the screen and come back.
    private Func<Task>? _retry;

    public SettingsPage(PreferencesService preferences, ProfileService profile)
    {
        InitializeComponent();

        _preferences = preferences;
        _profile = profile;

        // Both pickers are filled from the one place that owns their wording,
        // in the one order AppModes.All / Languages.All define — which is what
        // lets SelectedIndex be read back as a value below.
        ModePicker.ItemsSource = AppModes.All.Select(ModeLabels.For).ToList();
        LanguagePicker.ItemsSource = Languages.All.Select(Languages.DisplayNameOf).ToList();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadAsync();
    }

    // Nothing on a page the user is leaving should still hold focus.
    //
    // A MAUI Picker is an EditText on Android and its handler opens the
    // selection dialog when the control takes focus. A focused picker left
    // behind on a page the shell is replacing is one the platform's focus
    // manager can hand focus back to after the swap — and the dialog then
    // appears over the screen that replaced it, unprompted.
    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        ModePicker.Unfocus();
        LanguagePicker.Unfocus();
    }

    // Both endpoints, each reported on its own: preferences failing to load is
    // no reason to leave the mode blank, or the other way round.
    private async Task LoadAsync()
    {
        if (_navigated)
        {
            return;
        }

        var failed = false;

        try
        {
            Bind(await _preferences.GetAsync());
        }
        catch (Exception)
        {
            failed = true;
        }

        try
        {
            BindMode(await _profile.GetModeAsync());
        }
        catch (Exception)
        {
            failed = true;
        }

        if (failed)
        {
            ShowStatus(SettingsLabels.LoadFailed, LoadAsync);
        }
        else
        {
            ShowStatus(null);
        }
    }

    // Changing mode is the same PATCH /profile/mode that ModeSelectionPage
    // makes, through the same ProfileService method — there is deliberately no
    // second code path for "changing" a mode versus "choosing" one.
    //
    // It changes nothing else. Mode is a persona the app is drawn for, not an
    // account: the diary, the plan and the progress behind it stay exactly
    // where they were, and switching back finds them intact.
    private void OnModeChanged(object? sender, EventArgs e)
    {
        // The guard that stops a load — or a cancelled picker — from being read
        // as a mode change. See PickerGuard, where it is tested.
        if (!PickerGuard.IsGenuineModeChange(
                ModePicker.SelectedIndex, _storedMode, _bindingMode, out var selected))
        {
            return;
        }

        _ = ChangeModeAsync(selected);
    }

    private async Task ChangeModeAsync(AppMode mode)
    {
        ModePicker.IsEnabled = false;

        // Whether this call ended by leaving the page, read in the finally
        // below to decide whether re-enabling the picker is still safe.
        var left = false;

        try
        {
            // The route comes back from ProfileService, so this page does not
            // decide where a mode leads any more than ModeSelectionPage does.
            var route = await _profile.SetModeAsync(mode);

            _storedMode = mode;

            ShowStatus(null);

            // Absolute route ("//parent-dashboard"), which replaces the stack
            // rather than pushing onto it. That is also what swaps the tab set:
            // each mode is its own TabBar in AppShell.xaml, and navigating into
            // one makes it the shell's current item — so the user lands on the
            // new mode's dashboard with the new mode's tabs, not on Settings
            // with stale content.
            //
            // Through AppNavigator for the reason ModeSelectionPage uses it: an
            // unresolvable route returns false instead of throwing out of an
            // async continuation and taking the app down on Android.

            // Focus is dropped before the shell swaps pages, not after: once
            // this page is gone there is no reliable moment left to take focus
            // off a control that belongs to it.
            ModePicker.Unfocus();

            if (await AppNavigator.GoAsync(route))
            {
                left = true;
                _navigated = true;
            }
            else
            {
                // The change was stored, so this is not offered as a retry of
                // the save — repeating a PATCH that succeeded would be a lie
                // about what failed.
                ShowStatus(SettingsLabels.ModeSavedButScreenFailed);
            }
        }
        catch (Exception)
        {
            ShowStatus(SettingsLabels.ModeChangeFailed, () => ChangeModeAsync(mode));

            // Same rule the preference controls follow: a refused change must
            // not leave the picker showing a mode the server never stored. The
            // retry above still carries the mode the user asked for.
            try
            {
                BindMode(await _profile.GetModeAsync());
            }
            catch (Exception)
            {
                // Already reported; leave the picker as it is.
            }
        }
        finally
        {
            // Only while the user is still looking at this page.
            //
            // This is the line that put the mode dialog on the dashboard.
            // Disabling an EditText clears its focus; re-enabling it makes it
            // focusable again, and Android restores focus to the view that had
            // it — firing the picker's focus handler and opening its dialog.
            // Running that after the shell had already swapped in the dashboard
            // meant the dialog opened over the dashboard, showing whatever this
            // by-then-discarded page's picker still held rather than the live
            // mode.
            if (!left)
            {
                ModePicker.IsEnabled = true;
            }
        }
    }

    private void OnNotificationsToggled(object? sender, ToggledEventArgs e) =>
        _ = ApplyAsync(new PreferencesUpdate { NotificationsEnabled = e.Value });

    private void OnSafeModeToggled(object? sender, ToggledEventArgs e) =>
        _ = ApplyAsync(new PreferencesUpdate { SafeModeDefault = e.Value });

    private void OnAppLockToggled(object? sender, ToggledEventArgs e) =>
        _ = ApplyAsync(new PreferencesUpdate { AppLockEnabled = e.Value });

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        // As with the mode picker: a load, a cancelled picker, or the row that
        // was already showing is not a change worth a request.
        if (!PickerGuard.IsGenuineLanguageChange(
                LanguagePicker.SelectedIndex, _storedLanguage, _bindingPreferences, out var selected))
        {
            return;
        }

        _ = ApplyAsync(new PreferencesUpdate { Language = selected });
    }

    private async Task ApplyAsync(PreferencesUpdate update)
    {
        if (_bindingPreferences)
        {
            return;
        }

        try
        {
            // Rebind from what the API stored rather than from what was sent:
            // a refused change must not leave the control showing the new value.
            Bind(await _preferences.UpdateAsync(update));
            ShowStatus(null);
        }
        catch (Exception)
        {
            ShowStatus(SettingsLabels.SaveFailed, () => ApplyAsync(update));

            try
            {
                Bind(await _preferences.GetAsync());
            }
            catch (Exception)
            {
                // Already reported; leave the controls as they are.
            }
        }
    }

    private async void OnPrivacyClicked(object? sender, EventArgs e) =>
        await AppNavigator.GoAsync(AppRoutes.Privacy);

    private void OnRetryClicked(object? sender, EventArgs e)
    {
        if (_retry is not { } retry)
        {
            return;
        }

        // Cleared before running, so a retry that fails again installs its own
        // action rather than stacking on this one.
        ShowStatus(null);

        _ = retry();
    }

    private void Bind(UserPreferences preferences)
    {
        if (_navigated)
        {
            return;
        }

        _bindingPreferences = true;

        try
        {
            NotificationsSwitch.IsToggled = preferences.NotificationsEnabled;
            SafeModeSwitch.IsToggled = preferences.SafeModeDefault;
            AppLockSwitch.IsToggled = preferences.AppLockEnabled;

            var index = Languages.IndexOf(preferences.Language);

            // A language this build does not know falls back to the first row.
            var row = index >= 0 ? index : 0;

            // Written only when the control is showing something else. The
            // event guard above already stops a write being read as a change;
            // this stops the write happening at all, which is the only version
            // the native control cannot react to in some other way.
            if (LanguagePicker.SelectedIndex != row)
            {
                LanguagePicker.SelectedIndex = row;
            }

            // Recorded as what the picker now shows, not as what the server
            // said: treating an unknown value as "stored" would make the
            // user's next pick of that first row look like a no-op.
            _storedLanguage = Languages.All[row];
        }
        finally
        {
            _bindingPreferences = false;
        }
    }

    // Kept apart from Bind so that saving a preference cannot disturb the mode
    // picker, and so a null mode stays unselected: an account that has never
    // chosen one must not be shown a mode it does not have.
    private void BindMode(AppMode? mode)
    {
        if (_navigated)
        {
            return;
        }

        // Recorded whether or not the control needs touching: this is what
        // OnModeChanged compares against, and it is the answer from the server
        // either way.
        _storedMode = mode;

        var row = AppModes.IndexOf(mode);

        // The picker already shows the right mode on almost every load, because
        // the value being bound is the one it was last set to. Skipping the
        // write is what keeps a load from reaching the native control at all.
        if (ModePicker.SelectedIndex == row)
        {
            return;
        }

        _bindingMode = true;

        try
        {
            ModePicker.SelectedIndex = row;
        }
        finally
        {
            _bindingMode = false;
        }
    }

    private void ShowStatus(string? message, Func<Task>? retry = null)
    {
        _retry = retry;

        StatusLabel.Text = message;
        StatusPanel.IsVisible = message is not null;
        RetryButton.IsVisible = retry is not null;
    }
}
