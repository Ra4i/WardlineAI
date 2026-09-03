using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

// Reads preferences on load and writes each change straight back, so a value is
// never held only in the UI: relaunching shows what the server stored.
public partial class SettingsPage : ContentPage
{
    private readonly PreferencesService _preferences;
    private readonly ProfileService _profile;

    // Assigning a Switch's IsToggled or a Picker's SelectedIndex raises the same
    // event a tap does. Without this guard, binding the loaded values would PATCH
    // every one of them straight back.
    private bool _binding;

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

        try
        {
            Bind(await _preferences.GetAsync());
        }
        catch (Exception)
        {
            ShowStatus("Could not load your settings.");
        }

        // Separately, because it is a different endpoint: preferences failing
        // to load is no reason to leave the mode blank, or the other way round.
        try
        {
            BindMode(await _profile.GetModeAsync());
        }
        catch (Exception)
        {
            ShowStatus("Could not load your settings.");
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
        if (_binding || ModePicker.SelectedIndex < 0)
        {
            return;
        }

        _ = ChangeModeAsync(AppModes.All[ModePicker.SelectedIndex]);
    }

    private async Task ChangeModeAsync(AppMode mode)
    {
        ModePicker.IsEnabled = false;

        try
        {
            // The route comes back from ProfileService, so this page does not
            // decide where a mode leads any more than ModeSelectionPage does.
            var route = await _profile.SetModeAsync(mode);

            ShowStatus(null);

            // Through AppNavigator for the reason ModeSelectionPage uses it: an
            // unresolvable route returns false instead of throwing out of an
            // async continuation and taking the app down on Android.
            if (!await AppNavigator.GoAsync(route))
            {
                ShowStatus("Your mode was saved, but that screen could not be opened.");
            }
        }
        catch (Exception)
        {
            ShowStatus("Could not change your mode.");

            // Same rule the preference controls follow: a refused change must
            // not leave the picker showing a mode the server never stored.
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
            ModePicker.IsEnabled = true;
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
        if (LanguagePicker.SelectedIndex < 0)
        {
            return;
        }

        _ = ApplyAsync(new PreferencesUpdate { Language = Languages.All[LanguagePicker.SelectedIndex] });
    }

    private async Task ApplyAsync(PreferencesUpdate update)
    {
        if (_binding)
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
            ShowStatus("Could not save that change.");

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

    private void Bind(UserPreferences preferences)
    {
        _binding = true;

        try
        {
            NotificationsSwitch.IsToggled = preferences.NotificationsEnabled;
            SafeModeSwitch.IsToggled = preferences.SafeModeDefault;
            AppLockSwitch.IsToggled = preferences.AppLockEnabled;

            var index = Languages.IndexOf(preferences.Language);
            LanguagePicker.SelectedIndex = index >= 0 ? index : 0;
        }
        finally
        {
            _binding = false;
        }
    }

    // Kept apart from Bind so that saving a preference cannot disturb the mode
    // picker, and so a null mode stays unselected: an account that has never
    // chosen one must not be shown a mode it does not have.
    private void BindMode(AppMode? mode)
    {
        _binding = true;

        try
        {
            ModePicker.SelectedIndex = AppModes.IndexOf(mode);
        }
        finally
        {
            _binding = false;
        }
    }

    private void ShowStatus(string? message)
    {
        StatusLabel.Text = message;
        StatusLabel.IsVisible = message is not null;
    }
}
