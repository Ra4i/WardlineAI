
namespace WardlineAI.Maui.Pages.Preferences;

public partial class SettingsPage : ContentPage
{
    private readonly PreferencesService _preferences;
    private readonly ProfileService _profile;

    private bool _bindingPreferences;
    private bool _bindingMode;

    private AppMode? _storedMode;
    private string? _storedLanguage;

    private bool _navigated;

    private Func<Task>? _retry;

    public SettingsPage(PreferencesService preferences, ProfileService profile)
    {
        InitializeComponent();

        _preferences = preferences;
        _profile = profile;

        ModePicker.ItemsSource = AppModes.Selectable.Select(ModeLabels.For).ToList();
        LanguagePicker.ItemsSource = Languages.All.Select(Languages.DisplayNameOf).ToList();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        ModePicker.Unfocus();
        LanguagePicker.Unfocus();
    }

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

    private void OnModeChanged(object? sender, EventArgs e)
    {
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

        var left = false;

        try
        {
            var route = await _profile.SetModeAsync(mode);

            _storedMode = mode;

            ShowStatus(null);

            ModePicker.Unfocus();

            if (await AppNavigator.GoAsync(route))
            {
                left = true;
                _navigated = true;
            }
            else
            {
                ShowStatus(SettingsLabels.ModeSavedButScreenFailed);
            }
        }
        catch (Exception)
        {
            ShowStatus(SettingsLabels.ModeChangeFailed, () => ChangeModeAsync(mode));

            try
            {
                BindMode(await _profile.GetModeAsync());
            }
            catch (Exception)
            {
            }
        }
        finally
        {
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

            var row = index >= 0 ? index : 0;

            if (LanguagePicker.SelectedIndex != row)
            {
                LanguagePicker.SelectedIndex = row;
            }

            _storedLanguage = Languages.All[row];
        }
        finally
        {
            _bindingPreferences = false;
        }
    }

    private void BindMode(AppMode? mode)
    {
        if (_navigated)
        {
            return;
        }

        _storedMode = mode;

        var row = mode is { } current && AppModes.IsSelectable(current) ? AppModes.IndexOf(current) : -1;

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
