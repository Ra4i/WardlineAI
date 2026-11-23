using WardlineAI.Maui.Controls;

namespace WardlineAI.Maui.Pages.Safety;

public sealed class SafeModePage : ContentPage
{
    private readonly SafeModeService _safeMode;
    private readonly TrustedContactsService _contacts;
    private readonly IGeolocationProvider _geolocation;
    private readonly SafeModeLocationTimer _locationTimer;

    private readonly Switch _toggle = new() { AutomationId = "safe-mode:toggle" };
    private readonly Label _statusLabel = new() { VerticalOptions = LayoutOptions.Center };
    private readonly Border _statusCard = new();
    private readonly Entry _thresholdEntry = new BorderlessEntry { Keyboard = Keyboard.Numeric, HorizontalTextAlignment = TextAlignment.Center };

    private readonly Label _messageLabel = new()
    {
        IsVisible = false,
        AutomationId = "safe-mode:message",
    };

    private readonly Border _messageCard = new() { IsVisible = false };

    // The shortest time the server accepts; shown under the threshold field so
    // a smaller number is not silently turned into a larger one.
    private readonly Label _minimumLabel = new()
    {
        AutomationId = "safe-mode:minimum",
        FontSize = 13,
        IsVisible = false,
    };

    // A filled dot beside the status text, so "on" differs from "off" by more than colour.
    private readonly Border _statusDot = new()
    {
        WidthRequest = 14,
        HeightRequest = 14,
        StrokeThickness = 2,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 7 },
        VerticalOptions = LayoutOptions.Center,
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

        _messageCard.Style = AppResources.StyleOf("Card");
        _messageCard.BackgroundColor = AppResources.ColorOf("PrimarySoft");
        _messageCard.Content = _messageLabel;
        _messageLabel.TextColor = AppResources.ColorOf("Text");

        _statusCard.Style = AppResources.StyleOf("Card");
        _statusCard.Padding = new Thickness(16, 12);
        _statusCard.Content = new HorizontalStackLayout
        {
            Spacing = 12,
            Children = { _statusDot, _statusLabel },
        };

        var thresholdFrame = new Border
        {
            Style = AppResources.StyleOf("InputFrame"),
            WidthRequest = 88,
            Content = _thresholdEntry,
        };

        var toggleCard = new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20, 16),
            Content = new VerticalStackLayout
            {
                Spacing = 16,
                Children =
                {
                    ToggleRow(SafetyLabels.SafeModeTitle, _toggle, heading: true),
                    _statusCard,
                },
            },
        };

        var thresholdCard = new Border
        {
            Style = AppResources.StyleOf("Card"),
            Padding = new Thickness(20, 16),
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                Children = { ToggleRow(SafetyLabels.SafeModeThreshold, thresholdFrame), _minimumLabel },
            },
        };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(16, 16, 16, 112),
                Spacing = 16,
                Children =
                {
                    new Label { Text = SafetyLabels.SafeModeExplanation, TextColor = AppResources.ColorOf("TextMuted") },
                    new Label { Text = SafetyLabels.SafeModeLocationOnlyWhileOpen, TextColor = AppResources.ColorOf("TextMuted") },
                    toggleCard,
                    thresholdCard,
                    _messageCard,
                },
            },
        };

        ShowStatusLook(false);
        _statusLabel.Text = SafetyLabels.SafeModeOff;
        ShowMessage(null);
    }

    private static Grid ToggleRow(string label, View control, bool heading = false)
    {
        var grid = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            ColumnSpacing = 12,
        };

        var text = new Label { Text = label, VerticalOptions = LayoutOptions.Center };

        if (heading)
        {
            text.Style = AppResources.StyleOf("HeadingLabel");
        }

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

            var status = await _safeMode.GetStatusAsync();
            Bind(status);

            var notice = SafeModeMessages.ForNotice(status);
            ShowMessage(notice);

            if (notice is not null)
            {
                await DismissNoticeAsync();
            }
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

            _minimumLabel.Text = string.Format(SafetyLabels.SafeModeThresholdMinimum, status.MinInactivityThresholdMinutes);
            _minimumLabel.IsVisible = status.MinInactivityThresholdMinutes > 0;
            _minimumLabel.TextColor = AppResources.ColorOf("TextMuted");
            _statusLabel.Text = status.IsActive ? SafetyLabels.SafeModeOn : SafetyLabels.SafeModeOff;
            ShowStatusLook(status.IsActive);

            SafeModeIndicator.Instance.IsActive = status.IsActive;

            if (status.IsActive)
            {
                _locationTimer.Start(SafeModeLocationTimer.DefaultInterval);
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
        catch (Exception failure)
        {
            RevertToggle(false);
            ShowMessage(SafeModeMessages.ForFailure(failure));
        }
    }

    // The notice is on screen; tell the server so it is not shown again. If this
    // fails the notice simply comes back next time, which is the safe direction.
    private async Task DismissNoticeAsync()
    {
        try
        {
            await _safeMode.DismissNoticeAsync();
        }
        catch (Exception)
        {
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
        catch (Exception failure)
        {
            ShowMessage(SafeModeMessages.ForFailure(failure));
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

    private void ShowStatusLook(bool isActive)
    {
        var primary = AppResources.ColorOf("Primary");

        _statusLabel.TextColor = AppResources.ColorOf(isActive ? "Text" : "TextMuted");
        _statusLabel.FontAttributes = isActive ? FontAttributes.Bold : FontAttributes.None;
        _statusCard.BackgroundColor = AppResources.ColorOf(isActive ? "PrimarySoft" : "Surface");
        _statusDot.BackgroundColor = isActive ? primary : Colors.Transparent;
        _statusDot.Stroke = new SolidColorBrush(isActive ? primary : AppResources.ColorOf("InputBorder"));
    }

    private void ShowMessage(string? message)
    {
        _messageLabel.Text = message;
        _messageLabel.IsVisible = message is not null;
        _messageCard.IsVisible = message is not null;
    }
}
