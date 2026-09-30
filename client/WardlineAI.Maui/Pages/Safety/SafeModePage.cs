namespace WardlineAI.Maui.Pages.Safety;

public sealed class SafeModePage : ContentPage
{
    private static readonly TimeSpan LocationInterval = TimeSpan.FromMinutes(5);

    private readonly SafeModeService _safeMode;
    private readonly TrustedContactsService _contacts;
    private readonly IGeolocationProvider _geolocation;
    private readonly SafeModeLocationTimer _locationTimer;

    private readonly Switch _toggle = new() { AutomationId = "safe-mode:toggle" };
    private readonly Label _statusLabel = new() { FontSize = 18, FontAttributes = FontAttributes.Bold };
    private readonly Entry _thresholdEntry = new() { Keyboard = Keyboard.Numeric, WidthRequest = 80 };

    private readonly Label _messageLabel = new()
    {
        FontSize = 14,
        HorizontalTextAlignment = TextAlignment.Center,
        IsVisible = false,
        AutomationId = "safe-mode:message",
    };

    private bool _binding;
    private bool _busy;

    private IReadOnlyList<TrustedContact> _availableContacts = [];

    public SafeModePage(
        SafeModeService safeMode,
        TrustedContactsService contacts,
        IGeolocationProvider geolocation,
        SafeModeLocationTimer locationTimer)
    {
        _safeMode = safeMode;
        _contacts = contacts;
        _geolocation = geolocation;
        _locationTimer = locationTimer;

        Title = SafetyLabels.SafeModeTitle;
        Shell.SetNavBarIsVisible(this, true);

        _toggle.Toggled += OnToggled;
        _thresholdEntry.Completed += OnThresholdChanged;
        _thresholdEntry.Unfocused += OnThresholdChanged;

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24),
                Spacing = 20,
                Children =
                {
                    new Label { Text = SafetyLabels.SafeModeExplanation, FontSize = 15 },
                    ToggleRow(SafetyLabels.SafeModeTitle, _toggle),
                    _statusLabel,
                    ToggleRow(SafetyLabels.SafeModeThreshold, _thresholdEntry),
                    _messageLabel,
                },
            },
        };

        ShowMessage(null);
    }

    private static Grid ToggleRow(string label, View control)
    {
        var grid = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            ColumnSpacing = 12,
        };

        var text = new Label { Text = label, VerticalOptions = LayoutOptions.Center };

        Grid.SetColumn(text, 0);
        Grid.SetColumn(control, 1);

        grid.Children.Add(text);
        grid.Children.Add(control);

        return grid;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;

        try
        {
            _availableContacts = await _contacts.ListAsync();
            Bind(await _safeMode.GetStatusAsync());
            ShowMessage(null);
        }
        catch (Exception)
        {
            ShowMessage(SafetyLabels.SafeModeLoadFailed);
        }
        finally
        {
            _busy = false;
        }
    }

    private void Bind(SafeModeStatus status)
    {
        _binding = true;

        try
        {
            _toggle.IsToggled = status.IsActive;
            _thresholdEntry.Text = status.InactivityThresholdMinutes.ToString();
            _statusLabel.Text = status.IsActive ? SafetyLabels.SafeModeOn : SafetyLabels.SafeModeOff;

            SafeModeIndicator.Instance.IsActive = status.IsActive;

            if (status.IsActive)
            {
                _locationTimer.Start(LocationInterval);
            }
            else
            {
                _ = _locationTimer.StopAsync();
            }
        }
        finally
        {
            _binding = false;
        }
    }

    private async void OnToggled(object? sender, ToggledEventArgs e)
    {
        if (_binding)
        {
            return;
        }

        if (e.Value)
        {
            await TurnOnAsync();
        }
        else
        {
            await TurnOffAsync();
        }
    }

    private async Task TurnOnAsync()
    {
        if (_availableContacts.Count == 0)
        {
            RevertToggle(false);

            Dispatcher.Dispatch(() => ShowMessage(SafetyLabels.SafeModeNeedsContact));
            return;
        }

        if (!await _geolocation.RequestPermissionAsync())
        {
            RevertToggle(false);
            ShowMessage(SafetyLabels.SafeModePermissionDenied);
            return;
        }

        try
        {
            var status = await _safeMode.ActivateAsync(
                [.. _availableContacts.Select(contact => contact.Id)], ParseThreshold());

            Bind(status);
            ShowMessage(null);
        }
        catch (Exception)
        {
            RevertToggle(false);
            ShowMessage(SafetyLabels.SafeModeActionFailed);
        }
    }

    private async Task TurnOffAsync()
    {
        await _locationTimer.StopAsync();

        try
        {
            Bind(await _safeMode.DeactivateAsync());
            ShowMessage(null);
        }
        catch (Exception)
        {
            SafeModeIndicator.Instance.IsActive = false;
            ShowMessage(SafetyLabels.SafeModeActionFailed);
        }
    }

    private async void OnThresholdChanged(object? sender, EventArgs e)
    {
        if (_binding || !_toggle.IsToggled || ParseThreshold() is not { } minutes)
        {
            return;
        }

        try
        {
            Bind(await _safeMode.UpdateSettingsAsync(trustedContactIds: null, minutes));
        }
        catch (Exception)
        {
            ShowMessage(SafetyLabels.SafeModeActionFailed);
        }
    }

    private void RevertToggle(bool value)
    {
        _binding = true;

        try
        {
            _toggle.IsToggled = value;
        }
        finally
        {
            Dispatcher.Dispatch(() => _binding = false);
        }
    }

    private int? ParseThreshold() =>
        int.TryParse(_thresholdEntry.Text, out var minutes) && minutes > 0 ? minutes : null;

    private void ShowMessage(string? message)
    {
        _messageLabel.Text = message;
        _messageLabel.IsVisible = message is not null;
    }
}
