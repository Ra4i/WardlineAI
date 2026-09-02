using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Pages;

// Reads preferences on load and writes each change straight back, so a value is
// never held only in the UI: relaunching shows what the server stored.
public partial class SettingsPage : ContentPage
{
    private readonly PreferencesService _preferences;

    // Assigning a Switch's IsToggled or a Picker's SelectedIndex raises the same
    // event a tap does. Without this guard, binding the loaded values would PATCH
    // every one of them straight back.
    private bool _binding;

    public SettingsPage(PreferencesService preferences)
    {
        InitializeComponent();

        _preferences = preferences;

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

    private void ShowStatus(string? message)
    {
        StatusLabel.Text = message;
        StatusLabel.IsVisible = message is not null;
    }
}
