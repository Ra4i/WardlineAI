namespace WardlineAI.Maui.Pages.Safety;

// The Safe Mode toggle: fully user-controlled, per TASK-023 — the user
// decides when it is on and, by way of who is in their trusted-contacts list,
// who may see it. Turning it on shares location with every contact currently
// on that list; there is no separate multi-select here, so managing who sees
// a session is done from TrustedContactsPage rather than duplicated on this
// screen.
//
// This is also the only place location capture starts or stops — see
// SafeModeLocationTimer, which sends nothing at all once stopped.
public sealed class SafeModePage : ContentPage
{
    // "Every few minutes, not continuous" — see TASK-023.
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

    // Set while a value loaded from the server is being written into a
    // control, so the same event that a tap raises is not read as one — the
    // same guard SettingsPage uses for its switches.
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

    // A label on the left, its control on the right — the same "label /
    // control" row SettingsPage's switches use, built with Grid.SetColumn
    // rather than the fluent Row()/Column() helpers, which this MAUI version
    // does not expose.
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

            // The shared banner every screen can show — see App.xaml's
            // SosOverlayTemplate and SafeModeIndicator.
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
        // Nobody to share with is refused before anything else is tried —
        // there is no point asking for a location permission Safe Mode could
        // not use anyway.
        if (_availableContacts.Count == 0)
        {
            RevertToggle(false);

            // Deferred so it lands after any stray re-entrant OnToggled from
            // RevertToggle's native flip has run and been ignored — otherwise
            // that re-entrant call's own ShowMessage(null) can win the race
            // and silently wipe this message.
            Dispatcher.Dispatch(() => ShowMessage(SafetyLabels.SafeModeNeedsContact));
            return;
        }

        // RULE: Safe Mode cannot turn on without location permission, and a
        // denial is explained rather than silently producing a session that
        // never sends anything.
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
        // Stopped before the server call, not after: OFF must mean "sending
        // nothing" the instant the switch moves, not once a request happens
        // to succeed.
        await _locationTimer.StopAsync();

        try
        {
            Bind(await _safeMode.DeactivateAsync());
            ShowMessage(null);
        }
        catch (Exception)
        {
            // The timer has already stopped regardless — the one guarantee
            // this screen must keep is never sending after OFF, not that the
            // server hears about it immediately.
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
            // Android's native Switch can raise its own Toggled event
            // asynchronously, after this call already returns — re-entering
            // OnToggled as though the user had tapped it. Clearing the guard
            // on the next UI loop tick, rather than immediately, keeps that
            // stray event ignored instead of being treated as a real toggle.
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
